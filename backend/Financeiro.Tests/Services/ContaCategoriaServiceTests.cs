using Financeiro.Application.Services;
using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;

namespace Financeiro.Tests.Services;

public class ContaServiceTests
{
    private const int UsuarioId = 1;

    private readonly AuthData _auth = new(UsuarioId);
    private readonly List<Conta> _contas =
    [
        new() { Id = 1, Descricao = "Nubank", SaldoInicial = 1000m, UsuarioId = UsuarioId },
        new() { Id = 2, Descricao = "Carteira", SaldoInicial = 200m, UsuarioId = UsuarioId },
        new() { Id = 3, Descricao = "Alheia", SaldoInicial = 50m, UsuarioId = 2 }
    ];
    private readonly List<Transacao> _transacoes = [];
    private readonly ContaService _service;

    public ContaServiceTests()
    {
        _service = new ContaService(Fakes.Repositorio(_contas), Fakes.Repositorio(_transacoes));
    }

    [Fact]
    public void SaldoEInicialMaisReceitasMenosDespesas()
    {
        Lancar(1, TipoTransacao.R, 3000m);
        Lancar(1, TipoTransacao.D, 500m);
        Lancar(1, TipoTransacao.R, 25.5m);
        Lancar(2, TipoTransacao.D, 150m);
        Lancar(3, TipoTransacao.R, 999m, usuarioId: 2);

        var saldos = _service.ListarComSaldos(_auth);

        Assert.Equal([1, 2], saldos.Select(c => c.Id).ToArray());
        var nubank = saldos[0];
        Assert.Equal(3025.5m, nubank.TotalReceitas);
        Assert.Equal(500m, nubank.TotalDespesas);
        Assert.Equal(1000m + 3025.5m - 500m, nubank.SaldoAtual);
        var carteira = saldos[1];
        Assert.Equal(0m, carteira.TotalReceitas);
        Assert.Equal(50m, carteira.SaldoAtual);
    }

    [Fact]
    public void ContaDeOutroUsuarioRespondeNaoEncontrada()
    {
        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Excluir(_auth, 3));
        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Atualizar(_auth, 3, new ContaRequest { Descricao = "Minha agora" }));
        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Excluir(_auth, 404));
        Assert.Equal("Alheia", _contas.Single(c => c.Id == 3).Descricao);
    }

    [Fact]
    public void ExcluirContaComTransacoesLancaConflito()
    {
        Lancar(1, TipoTransacao.R, 10m);

        Assert.Throws<ConflitoException>(() => _service.Excluir(_auth, 1));
        Assert.Contains(_contas, c => c.Id == 1);

        _service.Excluir(_auth, 2);
        Assert.DoesNotContain(_contas, c => c.Id == 2);
    }

    [Fact]
    public void CriarSemSaldoInicialUsaZero()
    {
        var criada = _service.Criar(_auth, new ContaRequest { Descricao = "  Poupança " });

        Assert.Equal("Poupança", criada.Descricao);
        Assert.Equal(0m, criada.SaldoInicial);
        Assert.Equal(0m, criada.SaldoAtual);
        Assert.Equal(UsuarioId, _contas.Single(c => c.Id == criada.Id).UsuarioId);
    }

    private void Lancar(int contaId, TipoTransacao tipo, decimal valor, int usuarioId = UsuarioId)
        => _transacoes.Add(new Transacao
        {
            Id = _transacoes.Count + 1,
            Descricao = "t",
            Valor = valor,
            Tipo = tipo,
            ContaId = contaId,
            CategoriaId = 1,
            UsuarioId = usuarioId
        });
}

public class CategoriaServiceTests
{
    private const int UsuarioId = 1;

    private readonly AuthData _auth = new(UsuarioId);
    private readonly List<Categoria> _categorias =
    [
        new() { Id = 1, Descricao = "Mercado", Tipo = TipoCategoria.D, UsuarioId = UsuarioId },
        new() { Id = 2, Descricao = "Lazer", Tipo = TipoCategoria.D, UsuarioId = UsuarioId },
        new() { Id = 3, Descricao = "Alheia", Tipo = TipoCategoria.A, UsuarioId = 2 }
    ];
    private readonly List<Transacao> _transacoes = [];
    private readonly CategoriaService _service;

    public CategoriaServiceTests()
    {
        _service = new CategoriaService(Fakes.Repositorio(_categorias), Fakes.Repositorio(_transacoes));
    }

    [Fact]
    public void CategoriaDeOutroUsuarioRespondeNaoEncontrada()
    {
        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Excluir(_auth, 3));
        Assert.Throws<RecursoNaoEncontradoException>(() => _service.Atualizar(_auth, 3, new CategoriaRequest { Descricao = "Minha" }));
        Assert.Equal("Alheia", _categorias.Single(c => c.Id == 3).Descricao);
    }

    [Fact]
    public void ExcluirCategoriaComTransacoesLancaConflito()
    {
        _transacoes.Add(new Transacao { Id = 1, Descricao = "t", Valor = 1m, ContaId = 1, CategoriaId = 1, UsuarioId = UsuarioId });

        Assert.Throws<ConflitoException>(() => _service.Excluir(_auth, 1));
        Assert.Contains(_categorias, c => c.Id == 1);

        _service.Excluir(_auth, 2);
        Assert.DoesNotContain(_categorias, c => c.Id == 2);
    }

    [Fact]
    public void ListarTrazSoAsDoUsuario()
    {
        var lista = _service.Listar(_auth);

        Assert.Equal(["Mercado", "Lazer"], lista.Select(c => c.Descricao).ToArray());
        Assert.Equal("D", lista[0].Tipo);
    }

    [Fact]
    public void CriarSemTipoUsaAmbos()
    {
        var criada = _service.Criar(_auth, new CategoriaRequest { Descricao = " Pets " });

        Assert.Equal("Pets", criada.Descricao);
        Assert.Equal("A", criada.Tipo);
    }
}
