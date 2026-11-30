using Financeiro.Api;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financeiro.Tests.Integracao;

// Sobe a API inteira (Startup real) com EF InMemory no lugar do PostgreSQL e um publicador de eventos em
// memória no lugar do Kafka. DrenarFila() faz o papel do consumidor Kafka (equivalente ao InMemoryConnector
// do teste Quarkus): processa os eventos publicados chamando ITransacaoService.ProcessarEvento.
public class FinanceiroApiFactory : WebApplicationFactory<Program>
{
    public const string JwtSecretTeste = "chave-de-teste-com-mais-de-32-bytes-0123456789abcdef";

    private readonly string _nomeBanco = $"financeiro-testes-{Guid.NewGuid()}";

    public PublicadorEventosEmMemoria Publicador { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = JwtSecretTeste,
                ["Jwt:Issuer"] = "financeiro-api",
                ["Jwt:Audience"] = "financeiro-web",
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=nao-usado;Username=x;Password=x",
                ["Kafka:Habilitado"] = "false"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Remove o UseNpgsql registrado pelo Startup e usa o provedor em memória.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_nomeBanco));

            services.RemoveAll<ITransacaoEventPublisher>();
            services.AddSingleton<ITransacaoEventPublisher>(Publicador);
        });
    }

    // Entrega os eventos pendentes ao serviço (como o consumidor Kafka faria) e devolve quantos processou.
    public int DrenarFila()
    {
        var eventos = Publicador.Retirar();
        foreach (var evento in eventos)
        {
            using var scope = Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITransacaoService>().ProcessarEvento(evento);
        }

        return eventos.Count;
    }
}

public class PublicadorEventosEmMemoria : ITransacaoEventPublisher
{
    private readonly object _trava = new();
    private readonly List<TransacaoEvento> _eventos = [];

    public void Publicar(TransacaoEvento evento)
    {
        lock (_trava)
        {
            _eventos.Add(evento);
        }
    }

    public IReadOnlyList<TransacaoEvento> Retirar()
    {
        lock (_trava)
        {
            var copia = _eventos.ToList();
            _eventos.Clear();
            return copia;
        }
    }
}
