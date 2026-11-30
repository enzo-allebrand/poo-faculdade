using Financeiro.Application.Services;
using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using NSubstitute;

namespace Financeiro.Tests.Services;

// Porte do TransacaoServiceTest (Java) + filtros e processamento de transferência.
public class TransacaoServiceTests
{
    private const int UsuarioId = 10;
    private const int OutroUsuarioId = 99;

    private readonly AuthData _auth = new(UsuarioId);
    private readonly List<Transacao> _transacoes = [];
    private readonly List<Conta> _contas = [];
    private readonly List<Categoria> _categorias = [];
    private readonly List<TransacaoEvento> _eventos = [];
    private readonly UnitOfWorkFake _unitOfWork = Fakes.UnitOfWork();
    private readonly TransacaoService _service;

    public TransacaoServiceTests()
    {
        _contas.Add(new Conta { Id = 1, Descricao = "Nubank", SaldoInicial = 0m, UsuarioId = UsuarioId });
        _contas.Add(new Conta { Id = 2, Descricao = "Carteira", SaldoInicial = 0m, UsuarioId = UsuarioId });
        _contas.Add(new Conta { Id = 3, Descricao = "Conta alheia", SaldoInicial = 0m, UsuarioId = OutroUsuarioId });
        _categorias.Add(new Categoria { Id = 2, Descricao = "Alimentação", Tipo = TipoCategoria.D, UsuarioId = UsuarioId });

        var publisher = Substitute.For<ITransacaoEventPublisher>();
        publisher.When(x => x.Publicar(Arg.Any<TransacaoEvento>())).Do(c => _eventos.Add(c.Arg<TransacaoEvento>()));

        _service = new TransacaoService(
            Fakes.Repositorio(_transacoes),
            Fakes.Repositorio(_contas),
            Fakes.Repositorio(_categorias),
            publisher,
            _unitOfWork.Substituto);
    }

    [Fact]
    public void NaoPermiteTransferenciaEntreAMesmaConta()
    {
        var dto = new TransferenciaDTO { ContaOrigemId = 1, ContaDestinoId = 1, Valor = 100m, Descricao = "Teste", Datatransacao = DateTime.Now };

        Assert.Throws<RegraNegocioException>(() => _service.SolicitarTransferencia(_auth, dto));
        Assert.Empty(_eventos);
    }

    [Fact]
    public void EnfileiraLancamentoEProcessaEventoComIdempotencia()
    {
        var res = _service.SolicitarLancamento(_auth, new TransacaoRequest
        {
            Descricao = "Almoço",
            Valor = 45m,
            Tipo = "D",
            Datatransacao = DateTime.Now,
            ContaId = 1,
            CategoriaId = 2
        });

        Assert.Equal("ENFILEIRADO", res.Status);
        var evento = Assert.Single(_eventos);
        Assert.Equal(res.CorrelationId, evento.CorrelationId);
        Assert.Equal(TransacaoEvento.OperacaoLancamento, evento.Operacao);
        Assert.Empty(_transacoes);

        // Processa o mesmo evento duas vezes para validar idempotência.
        _service.ProcessarEvento(evento);
        _service.ProcessarEvento(evento);

        var gravada = Assert.Single(_transacoes);
        Assert.Equal("Almoço", gravada.Descricao);
        Assert.Equal(TipoTransacao.D, gravada.Tipo);
        Assert.Equal(UsuarioId, gravada.UsuarioId);
        Assert.Equal(evento.CorrelationId, gravada.CorrelationId);
    }

    [Fact]
    public void LancamentoEmContaDeOutroUsuarioERejeitado()
    {
        var request = new TransacaoRequest { Descricao = "X", Valor = 1m, Tipo = "D", ContaId = 3, CategoriaId = 2 };

        Assert.Throws<RegraNegocioException>(() => _service.SolicitarLancamento(_auth, request));
        Assert.Empty(_eventos);
    }

    [Fact]
    public void ProcessarTransferenciaGravaDuasPernasECriaCategoriaTransferencia()
    {
        _service.SolicitarTransferencia(_auth, new TransferenciaDTO { ContaOrigemId = 1, ContaDestinoId = 2, Valor = 500m, Descricao = "Saque" });
        var evento = Assert.Single(_eventos);
        Assert.Equal(TransacaoEvento.OperacaoTransferencia, evento.Operacao);
        Assert.False(string.IsNullOrEmpty(evento.TransferenciaId));

        _service.ProcessarEvento(evento);
        _service.ProcessarEvento(evento);

        Assert.Equal(2, _transacoes.Count);
        var saida = Assert.Single(_transacoes, t => t.Tipo == TipoTransacao.D);
        var entrada = Assert.Single(_transacoes, t => t.Tipo == TipoTransacao.R);

        Assert.Equal(1, saida.ContaId);
        Assert.Equal(2, entrada.ContaId);
        Assert.Equal("Saque (para Carteira)", saida.Descricao);
        Assert.Equal("Saque (de Nubank)", entrada.Descricao);
        Assert.Equal(evento.TransferenciaId, saida.TransferenciaId);
        Assert.Equal(saida.TransferenciaId, entrada.TransferenciaId);
        Assert.All(_transacoes, t => Assert.Equal(500m, t.Valor));

        var categoriaCriada = Assert.Single(_categorias, c => c.Descricao == "Transferência");
        Assert.Equal(TipoCategoria.A, categoriaCriada.Tipo);
        Assert.Equal(UsuarioId, categoriaCriada.UsuarioId);
        Assert.All(_transacoes, t => Assert.Equal(categoriaCriada.Id, t.CategoriaId));
        Assert.True(_unitOfWork.Transacoes >= 1);
    }

    [Fact]
    public void ProcessarTransferenciaReusaCategoriaTransferenciaExistente()
    {
        _categorias.Add(new Categoria { Id = 7, Descricao = "Transferência", Tipo = TipoCategoria.A, UsuarioId = UsuarioId });
        _service.SolicitarTransferencia(_auth, new TransferenciaDTO { ContaOrigemId = 2, ContaDestinoId = 1, Valor = 10m });

        _service.ProcessarEvento(_eventos.Single());

        Assert.Equal(2, _categorias.Count);
        Assert.All(_transacoes, t => Assert.Equal(7, t.CategoriaId));
        Assert.Contains(_transacoes, t => t.Descricao == "Transferência entre contas (para Nubank)");
    }

    [Fact]
    public void ListarFiltradasComDataSemHoraIncluiODiaInteiro()
    {
        AdicionarTransacao(1, "Antes", new DateTime(2026, 1, 9, 23, 59, 59));
        AdicionarTransacao(2, "Início do dia", new DateTime(2026, 1, 10, 0, 0, 0));
        AdicionarTransacao(3, "Fim do dia", new DateTime(2026, 1, 10, 23, 59, 59, 999));
        AdicionarTransacao(4, "Depois", new DateTime(2026, 1, 11, 0, 0, 0));

        var resultado = _service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, null, "2026-01-10", "2026-01-10", null));

        Assert.Equal(["Fim do dia", "Início do dia"], resultado.Select(x => x.Descricao).ToArray());
    }

    [Theory]
    [InlineData("2026-13-45")]
    [InlineData("ontem")]
    public void ListarFiltradasComDataInvalidaLancaRegraNegocio(string data)
    {
        Assert.Throws<RegraNegocioException>(() => _service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, null, data, null, null)));
        Assert.Throws<RegraNegocioException>(() => _service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, null, null, data, null)));
    }

    [Fact]
    public void ListarFiltradasBuscaIgnoraMaiusculasESoTrazDoUsuario()
    {
        AdicionarTransacao(1, "Supermercado", new DateTime(2026, 1, 10));
        AdicionarTransacao(2, "Aluguel", new DateTime(2026, 1, 11));
        _transacoes.Add(new Transacao
        {
            Id = 3, Descricao = "Mercado alheio", Valor = 1m, Tipo = TipoTransacao.D, Datatransacao = new DateTime(2026, 1, 12),
            ContaId = 3, Conta = _contas[2], CategoriaId = 2, Categoria = _categorias[0], UsuarioId = OutroUsuarioId
        });

        var resultado = _service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, null, null, null, "  MERCADO "));

        var item = Assert.Single(resultado);
        Assert.Equal("Supermercado", item.Descricao);
        Assert.Equal("Nubank", item.ContaDescricao);
        Assert.Equal("Alimentação", item.CategoriaDescricao);
    }

    [Fact]
    public void ListarFiltradasComTipoDesconhecidoRetornaVazio()
    {
        AdicionarTransacao(1, "Qualquer", new DateTime(2026, 1, 10));

        Assert.Empty(_service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, "X", null, null, null)));
        Assert.Single(_service.ListarFiltradas(_auth, new TransacaoFiltro(null, null, "d", null, null, null)));
    }

    [Fact]
    public void ExcluirPernaDeTransferenciaRemoveAsDuas()
    {
        _service.SolicitarTransferencia(_auth, new TransferenciaDTO { ContaOrigemId = 1, ContaDestinoId = 2, Valor = 50m });
        _service.ProcessarEvento(_eventos.Single());
        var saida = _transacoes.Single(t => t.Tipo == TipoTransacao.D);

        _service.Excluir(_auth, saida.Id, excluirPar: true);

        Assert.Empty(_transacoes);
    }

    [Fact]
    public void ExcluirTransacaoDeOutroUsuarioLancaNaoEncontrado()
    {
        _transacoes.Add(new Transacao { Id = 5, Descricao = "Alheia", UsuarioId = OutroUsuarioId, ContaId = 3, CategoriaId = 2 });

        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Excluir(_auth, 5, excluirPar: true));
        Assert.Single(_transacoes);
    }

    private void AdicionarTransacao(int id, string descricao, DateTime data)
        => _transacoes.Add(new Transacao
        {
            Id = id,
            Descricao = descricao,
            Valor = 10m,
            Tipo = TipoTransacao.D,
            Datatransacao = data,
            ContaId = 1,
            Conta = _contas[0],
            CategoriaId = 2,
            Categoria = _categorias[0],
            UsuarioId = UsuarioId
        });
}
