using System.Text.Json;
using Confluent.Kafka;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Financeiro.Infrastructure.Messaging;

// Consome o tópico de transações e grava via ITransacaoService.ProcessarEvento (idempotente por
// CorrelationId). O offset só é confirmado depois de processar: se a API cair no meio, o evento é
// reprocessado. Evento que falha é registrado no log e ignorado (não trava a fila).
public class KafkaTransacaoConsumer : BackgroundService
{
    private readonly KafkaOptions _opcoes;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KafkaTransacaoConsumer> _logger;

    public KafkaTransacaoConsumer(KafkaOptions opcoes, IServiceScopeFactory scopeFactory, ILogger<KafkaTransacaoConsumer> logger)
    {
        _opcoes = opcoes;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.Run(() => Consumir(stoppingToken), stoppingToken);

    private void Consumir(CancellationToken stoppingToken)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _opcoes.BootstrapServers,
            GroupId = _opcoes.GrupoConsumidor,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = true,
            EnableAutoOffsetStore = false
        };

        using var consumer = new ConsumerBuilder<Ignore, string>(config)
            .SetErrorHandler((_, erro) => _logger.LogWarning("Kafka: {Erro}", erro.Reason))
            .Build();

        consumer.Subscribe(_opcoes.Topico);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<Ignore, string>? resultado;
                try
                {
                    resultado = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException ex)
                {
                    _logger.LogWarning(ex, "Erro ao ler mensagem do Kafka.");
                    continue;
                }

                if (resultado?.Message?.Value is null)
                {
                    continue;
                }

                Processar(resultado.Message.Value);
                consumer.StoreOffset(resultado);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Encerramento da aplicação.
        }
        finally
        {
            consumer.Close();
        }
    }

    private void Processar(string payload)
    {
        try
        {
            var evento = JsonSerializer.Deserialize<TransacaoEvento>(payload, TransacaoEventoJson.Opcoes);
            if (evento is null)
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITransacaoService>().ProcessarEvento(evento);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao processar evento Kafka de transação: {Payload}", payload);
        }
    }
}
