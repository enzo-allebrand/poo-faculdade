using Financeiro.Domain.Interfaces.Application;
using Financeiro.Infrastructure.Messaging;
using Financeiro.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Infrastructure;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services, IConfiguration configuration)
    {
        var kafka = KafkaOptions.Ler(configuration);
        services.AddSingleton(kafka);

        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();

        if (kafka.Habilitado)
        {
            services.AddSingleton<ITransacaoEventPublisher, KafkaTransacaoEventPublisher>();
            services.AddHostedService<KafkaTransacaoConsumer>();
        }
        else
        {
            // Sem Kafka (ex.: rodar localmente sem o broker): o evento é gravado na hora, na mesma requisição.
            services.AddScoped<ITransacaoEventPublisher, ProcessamentoDiretoEventPublisher>();
        }
    }
}
