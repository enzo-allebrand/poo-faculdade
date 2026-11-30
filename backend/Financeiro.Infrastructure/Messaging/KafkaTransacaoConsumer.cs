using System.Data.Common;
using System.Net.Sockets;
using System.Text.Json;
using Confluent.Kafka;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Financeiro.Infrastructure.Messaging;

// Consome o tópico de transações e grava via ITransacaoService.ProcessarEvento (idempotente por CorrelationId).
//  - Sucesso: confirma o offset.
//  - Falha temporária (banco fora do ar, timeout de rede): NÃO confirma; volta a ler o mesmo evento após uma espera
//    crescente (até 30 s), sem perder a transação que o usuário recebeu como "enfileirada".
//  - Falha definitiva (JSON inválido, regra de negócio, conta excluída/FK): registra no log e segue, para um evento
//    ruim não travar a fila.
// Se a API cair no meio, o offset não confirmado faz o evento ser lido de novo na próxima subida.
public class KafkaTransacaoConsumer : BackgroundService
{
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(30);

    private readonly KafkaOptions _opcoes;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KafkaTransacaoConsumer> _logger;

    public KafkaTransacaoConsumer(KafkaOptions opcoes, IServiceScopeFactory scopeFactory, ILogger<KafkaTransacaoConsumer> logger)
    {
        _opcoes = opcoes;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public enum ResultadoProcessamento
    {
        Sucesso,
        FalhaDefinitiva,
        FalhaTemporaria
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
        var tentativas = 0;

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

                if (Processar(resultado.Message.Value) == ResultadoProcessamento.FalhaTemporaria)
                {
                    tentativas++;
                    var espera = Espera(tentativas);
                    _logger.LogWarning("Falha temporária ao gravar o evento (offset {Offset}); nova tentativa em {Espera}s.",
                        resultado.TopicPartitionOffset, espera.TotalSeconds);

                    // Volta para o mesmo evento e continua chamando Consume (mantém o consumidor ativo no grupo).
                    consumer.Seek(resultado.TopicPartitionOffset);
                    stoppingToken.WaitHandle.WaitOne(espera);
                    continue;
                }

                tentativas = 0;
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

    public ResultadoProcessamento Processar(string payload)
    {
        TransacaoEvento? evento;
        try
        {
            evento = JsonSerializer.Deserialize<TransacaoEvento>(payload, TransacaoEventoJson.Opcoes);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Evento Kafka com JSON inválido descartado: {Payload}", payload);
            return ResultadoProcessamento.FalhaDefinitiva;
        }

        if (evento is null)
        {
            return ResultadoProcessamento.FalhaDefinitiva;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITransacaoService>().ProcessarEvento(evento);
            return ResultadoProcessamento.Sucesso;
        }
        catch (Exception ex) when (EhFalhaTemporaria(ex))
        {
            _logger.LogWarning(ex, "Falha temporária ao processar o evento {CorrelationId}.", evento.CorrelationId);
            return ResultadoProcessamento.FalhaTemporaria;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Evento Kafka descartado após erro definitivo: {Payload}", payload);
            return ResultadoProcessamento.FalhaDefinitiva;
        }
    }

    // Banco indisponível ou rede: o provedor marca a exceção como transitória (DbException.IsTransient) ou há
    // timeout/socket na cadeia. Violação de FK, regra de negócio etc. não são transitórias.
    public static bool EhFalhaTemporaria(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
        {
            if (atual is DbException { IsTransient: true } or TimeoutException or SocketException)
            {
                return true;
            }
        }

        return false;
    }

    public static TimeSpan Espera(int tentativa)
    {
        var segundos = Math.Pow(2, Math.Min(Math.Max(tentativa, 1) - 1, 5));
        return TimeSpan.FromSeconds(Math.Min(segundos, EsperaMaxima.TotalSeconds));
    }
}
