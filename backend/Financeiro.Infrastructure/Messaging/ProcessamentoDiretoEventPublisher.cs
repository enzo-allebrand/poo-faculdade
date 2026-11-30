using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Infrastructure.Messaging;

// Usado quando Kafka:Habilitado = false: em vez de publicar no tópico, processa o evento na hora (mesmo
// caminho do consumidor Kafka, ITransacaoService.ProcessarEvento). O service é resolvido sob demanda porque o
// próprio TransacaoService depende deste publisher.
public class ProcessamentoDiretoEventPublisher : ITransacaoEventPublisher
{
    private readonly IServiceProvider _serviceProvider;

    public ProcessamentoDiretoEventPublisher(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public void Publicar(TransacaoEvento evento)
        => _serviceProvider.GetRequiredService<ITransacaoService>().ProcessarEvento(evento);
}
