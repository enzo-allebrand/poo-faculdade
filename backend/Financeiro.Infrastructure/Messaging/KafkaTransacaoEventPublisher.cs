using System.Text.Json;
using Confluent.Kafka;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.Logging;

namespace Financeiro.Infrastructure.Messaging;

// Publica o evento e devolve na hora (a API responde 202). Falha de entrega vai para o log.
public sealed class KafkaTransacaoEventPublisher : ITransacaoEventPublisher, IDisposable
{
    private readonly IProducer<Null, string> _producer;
    private readonly string _topico;
    private readonly ILogger<KafkaTransacaoEventPublisher> _logger;

    public KafkaTransacaoEventPublisher(KafkaOptions opcoes, ILogger<KafkaTransacaoEventPublisher> logger)
    {
        _topico = opcoes.Topico;
        _logger = logger;
        _producer = new ProducerBuilder<Null, string>(new ProducerConfig
        {
            BootstrapServers = opcoes.BootstrapServers,
            Acks = Acks.Leader
        }).Build();
    }

    public void Publicar(TransacaoEvento evento)
    {
        var payload = JsonSerializer.Serialize(evento, TransacaoEventoJson.Opcoes);

        _producer.Produce(_topico, new Message<Null, string> { Value = payload }, relatorio =>
        {
            if (relatorio.Error.IsError)
            {
                _logger.LogError("Falha ao publicar o evento {CorrelationId} no Kafka: {Erro}", evento.CorrelationId, relatorio.Error.Reason);
            }
        });
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}
