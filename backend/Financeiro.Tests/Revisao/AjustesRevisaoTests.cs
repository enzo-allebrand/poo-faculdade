using System.Data.Common;
using System.Net;
using System.Net.Sockets;
using Financeiro.Api.Configuracao;
using Financeiro.Application.Services;
using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Infrastructure.Messaging;
using Financeiro.Tests.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Financeiro.Tests.Revisao;

// Testes dos ajustes feitos após o code review da migração.
public class AjustesRevisaoTests
{
    // ---------- Códigos de tipo: só as letras ----------

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("R,D")]
    [InlineData("X")]
    public void CodigoDeTransacaoInvalidoNaoViraTipo(string codigo)
        => Assert.Null(CodigosTipo.Transacao(codigo));

    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    [InlineData("R,A")]
    public void CodigoDeCategoriaInvalidoNaoViraTipo(string codigo)
        => Assert.Null(CodigosTipo.Categoria(codigo));

    [Theory]
    [InlineData("r", TipoTransacao.R)]
    [InlineData(" D ", TipoTransacao.D)]
    public void CodigoDeTransacaoValido(string codigo, TipoTransacao esperado)
        => Assert.Equal(esperado, CodigosTipo.Transacao(codigo));

    [Fact]
    public void CategoriaVaziaEhAmbos()
        => Assert.Equal(TipoCategoria.A, CodigosTipo.Categoria(" "));

    // ---------- Datas com fuso viram hora local sem fuso ----------

    [Fact]
    public void LancamentoComDataUtcPublicaEventoSemFuso()
    {
        var eventos = new List<TransacaoEvento>();
        var publisher = Substitute.For<ITransacaoEventPublisher>();
        publisher.When(x => x.Publicar(Arg.Any<TransacaoEvento>())).Do(c => eventos.Add(c.Arg<TransacaoEvento>()));

        var service = new TransacaoService(
            Fakes.Repositorio(new List<Transacao>()),
            Fakes.Repositorio(new List<Conta> { new() { Id = 1, Descricao = "Nubank", UsuarioId = 10 } }),
            Fakes.Repositorio(new List<Categoria> { new() { Id = 2, Descricao = "Mercado", Tipo = TipoCategoria.D, UsuarioId = 10 } }),
            publisher,
            Fakes.UnitOfWork().Substituto);

        var utc = new DateTime(2026, 11, 30, 13, 0, 0, DateTimeKind.Utc);
        service.SolicitarLancamento(new AuthData(10), new TransacaoRequest
        {
            Descricao = "Almoço", Valor = 10m, Tipo = "D", Datatransacao = utc, ContaId = 1, CategoriaId = 2
        });

        var data = Assert.Single(eventos).Datatransacao;
        Assert.Equal(DateTimeKind.Unspecified, data.Kind);
        Assert.Equal(utc.ToLocalTime().Ticks, data.Ticks);
    }

    [Fact]
    public void DataSemFusoMantemValorSemFuso()
    {
        var data = new DateTime(2026, 11, 30, 10, 15, 0, DateTimeKind.Unspecified);
        Assert.Equal(data, TransacaoService.DataSemFuso(data));
        Assert.Equal(DateTimeKind.Unspecified, TransacaoService.DataSemFuso(DateTime.Now).Kind);
    }

    // ---------- DB_URL mantém os parâmetros ----------

    [Fact]
    public void DbUrlMantemSslModeESchema()
    {
        var cs = new NpgsqlConnectionStringBuilder(ConexaoBanco.DeJdbc(
            "jdbc:postgresql://db:5433/financeiro?sslmode=require&currentSchema=app", "usuario", "senha"));

        Assert.Equal("db", cs.Host);
        Assert.Equal(5433, cs.Port);
        Assert.Equal("financeiro", cs.Database);
        Assert.Equal("usuario", cs.Username);
        Assert.Equal("senha", cs.Password);
        Assert.Equal(SslMode.Require, cs.SslMode);
        Assert.Equal("app", cs.SearchPath);
    }

    [Fact]
    public void DbUrlComParametroDesconhecidoFalhaNaSubida()
        => Assert.Throws<InvalidOperationException>(() => ConexaoBanco.DeJdbc("jdbc:postgresql://db:5432/fin?loggerLevel=DEBUG", "u", "s"));

    [Fact]
    public void ConnectionStringDiretaTemPrioridade()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=direto;Database=x",
            ["DB_URL"] = "jdbc:postgresql://legado:5432/y"
        }).Build();

        Assert.Equal("Host=direto;Database=x", ConexaoBanco.Montar(config));
    }

    // ---------- Kafka: valor vazio não sobrescreve o padrão ----------

    [Fact]
    public void KafkaSemConfiguracaoUsaLocalhost()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = ""
        }).Build();

        Assert.Equal("localhost:9092", KafkaOptions.Ler(config).BootstrapServers);
    }

    [Fact]
    public void KafkaAceitaVariavelLegada()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KAFKA_BOOTSTRAP_SERVERS"] = "kafka:9092"
        }).Build();

        Assert.Equal("kafka:9092", KafkaOptions.Ler(config).BootstrapServers);
    }

    [Fact]
    public void KafkaConfiguradoTemPrioridadeSobreLegado()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = "broker:29092",
            ["KAFKA_BOOTSTRAP_SERVERS"] = "kafka:9092"
        }).Build();

        Assert.Equal("broker:29092", KafkaOptions.Ler(config).BootstrapServers);
    }

    // ---------- Consumidor: falha temporária não descarta o evento ----------

    private sealed class DbExceptionFake(bool transitoria) : DbException("falha de banco")
    {
        public override bool IsTransient => transitoria;
    }

    [Fact]
    public void BancoIndisponivelEhFalhaTemporaria()
    {
        Assert.True(KafkaTransacaoConsumer.EhFalhaTemporaria(new InvalidOperationException("x", new DbExceptionFake(true))));
        Assert.True(KafkaTransacaoConsumer.EhFalhaTemporaria(new SocketException()));
        Assert.True(KafkaTransacaoConsumer.EhFalhaTemporaria(new TimeoutException()));
    }

    [Fact]
    public void RegraOuViolacaoDeBancoEhFalhaDefinitiva()
    {
        Assert.False(KafkaTransacaoConsumer.EhFalhaTemporaria(new RecursoNaoEncontradoException("Conta não encontrada.")));
        Assert.False(KafkaTransacaoConsumer.EhFalhaTemporaria(new InvalidOperationException("x", new DbExceptionFake(false))));
    }

    [Fact]
    public void EsperaCresceAteTrintaSegundos()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), KafkaTransacaoConsumer.Espera(1));
        Assert.Equal(TimeSpan.FromSeconds(4), KafkaTransacaoConsumer.Espera(3));
        Assert.Equal(TimeSpan.FromSeconds(30), KafkaTransacaoConsumer.Espera(50));
    }

    private const string EventoValido = """{"correlationId":"c1","operacao":"LANCAMENTO","usuarioId":1,"descricao":"x","valor":1,"tipo":"D","datatransacao":"2026-11-30T10:00:00","contaId":1,"categoriaId":1}""";

    // Consumidor com um ITransacaoService que lança a exceção informada (ou nada).
    private static KafkaTransacaoConsumer Consumidor(Exception? erro = null)
    {
        var service = Substitute.For<ITransacaoService>();
        if (erro is not null)
        {
            service.When(x => x.ProcessarEvento(Arg.Any<TransacaoEvento>())).Throw(erro);
        }

        var provider = new ServiceCollection().AddSingleton(service).BuildServiceProvider();
        return new KafkaTransacaoConsumer(new KafkaOptions(), provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<KafkaTransacaoConsumer>.Instance);
    }

    [Fact]
    public void ProcessarClassificaOResultado()
    {
        Assert.Equal(KafkaTransacaoConsumer.ResultadoProcessamento.Sucesso, Consumidor().Processar(EventoValido));

        Assert.Equal(KafkaTransacaoConsumer.ResultadoProcessamento.FalhaTemporaria,
            Consumidor(new InvalidOperationException("x", new DbExceptionFake(true))).Processar(EventoValido));

        Assert.Equal(KafkaTransacaoConsumer.ResultadoProcessamento.FalhaDefinitiva,
            Consumidor(new RecursoNaoEncontradoException("Conta não encontrada.")).Processar(EventoValido));

        Assert.Equal(KafkaTransacaoConsumer.ResultadoProcessamento.FalhaDefinitiva, Consumidor().Processar("{ não é json"));
    }

    // ---------- X-Forwarded-For só de proxies confiáveis ----------

    private static ForwardedHeadersOptions Opcoes(Dictionary<string, string?> valores)
    {
        var options = new ForwardedHeadersOptions();
        ProxiesConfiaveis.Configurar(options, new ConfigurationBuilder().AddInMemoryCollection(valores).Build());
        return options;
    }

    private static bool Confiavel(ForwardedHeadersOptions options, string ip)
    {
        var endereco = IPAddress.Parse(ip);
        return options.KnownProxies.Contains(endereco) || options.KnownIPNetworks.Any(n => n.Contains(endereco));
    }

    [Fact]
    public void PadraoConfiaSoEmRedesPrivadas()
    {
        var options = Opcoes([]);

        Assert.True(Confiavel(options, "172.18.0.5"));
        Assert.True(Confiavel(options, "10.1.2.3"));
        Assert.True(Confiavel(options, "127.0.0.1"));
        Assert.False(Confiavel(options, "203.0.113.10"));
        Assert.Equal(1, options.ForwardLimit);
    }

    [Fact]
    public void ProxiesConfiguradosSubstituemOPadrao()
    {
        var options = Opcoes(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:ProxiesConfiaveis:0"] = "172.20.0.0/16",
            ["ForwardedHeaders:ProxiesConfiaveis:1"] = "192.0.2.7"
        });

        Assert.True(Confiavel(options, "172.20.3.4"));
        Assert.True(Confiavel(options, "192.0.2.7"));
        Assert.False(Confiavel(options, "10.1.2.3"));
    }
}
