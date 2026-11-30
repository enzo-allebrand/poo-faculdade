using Financeiro.Domain.DTO.Eventos;

namespace Financeiro.Domain.Interfaces.Application;

// Publica eventos de transação para gravação assíncrona (Kafka).
public interface ITransacaoEventPublisher
{
    void Publicar(TransacaoEvento evento);
}
