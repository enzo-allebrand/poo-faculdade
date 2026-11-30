using Financeiro.Application.Services;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Financeiro.Tests.Services;

public class AuthServiceTests
{
    private readonly List<Usuario> _usuarios = [];
    private readonly List<Categoria> _categorias = [];
    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly UnitOfWorkFake _unitOfWork = Fakes.UnitOfWork().Para<Usuario>();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _usuarioRepository = Fakes.Repositorio(_usuarios);
        _categoriaRepository = Fakes.Repositorio(_categorias);
        _hasher.Hash(Arg.Any<string>()).Returns(c => "hash:" + c.Arg<string>());
        _hasher.Verificar(Arg.Any<string>(), Arg.Any<string>()).Returns(c => c.ArgAt<string>(1) == "hash:" + c.ArgAt<string>(0));

        _service = new AuthService(_usuarioRepository, _categoriaRepository, _hasher, _unitOfWork.Substituto);
    }

    [Fact]
    public void RegistrarComEmailDuplicadoLancaConflito()
    {
        _usuarios.Add(new Usuario { Id = 1, Nome = "Existente", Email = "enzo@setrem.edu.br", SenhaHash = "x" });

        // E-mail é normalizado (trim + minúsculas) antes da verificação.
        var ex = Assert.Throws<ConflitoException>(() =>
            _service.Registrar(new RegisterRequest { Nome = "Outro", Email = "  ENZO@setrem.edu.br ", Senha = "senha123" }));

        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
        Assert.Single(_usuarios);
        Assert.Empty(_categorias);
    }

    [Fact]
    public void RegistrarCriaUsuarioEAsSeteCategoriasPadraoDentroDaTransacao()
    {
        var gravacoesForaDaTransacao = 0;
        var gravacoesNaTransacao = 0;
        void Registrar() { if (_unitOfWork.EmTransacao) gravacoesNaTransacao++; else gravacoesForaDaTransacao++; }
        _usuarioRepository.When(x => x.Insert(Arg.Any<Usuario>())).Do(_ => Registrar());
        _categoriaRepository.When(x => x.InsertRange(Arg.Any<IEnumerable<Categoria>>())).Do(_ => Registrar());

        var resultado = _service.Registrar(new RegisterRequest { Nome = " Enzo ", Email = " Enzo@Setrem.edu.br", Senha = "senha123" });

        Assert.Equal(0, gravacoesForaDaTransacao);
        Assert.Equal(2, gravacoesNaTransacao);
        Assert.Equal(1, _unitOfWork.Transacoes);

        var usuario = Assert.Single(_usuarios);
        Assert.Equal("Enzo", usuario.Nome);
        Assert.Equal("enzo@setrem.edu.br", usuario.Email);
        Assert.Equal("hash:senha123", usuario.SenhaHash);

        Assert.Equal(usuario.Id, resultado.Auth.IdUsuario);
        Assert.Equal(new UserResponse(usuario.Id, "Enzo", "enzo@setrem.edu.br"), resultado.User);

        Assert.Equal(7, _categorias.Count);
        Assert.All(_categorias, c => Assert.Equal(usuario.Id, c.UsuarioId));
        Assert.Equal(
            ["Salário", "Freelance", "Alimentação", "Moradia", "Transporte", "Lazer", "Transferência"],
            _categorias.Select(c => c.Descricao).ToArray());
        Assert.Equal(TipoCategoria.R, _categorias.Single(c => c.Descricao == "Salário").Tipo);
        Assert.Equal(TipoCategoria.D, _categorias.Single(c => c.Descricao == "Moradia").Tipo);
        Assert.Equal(TipoCategoria.A, _categorias.Single(c => c.Descricao == "Transferência").Tipo);
        _categoriaRepository.Received(1).InsertRange(Arg.Any<IEnumerable<Categoria>>());
    }

    [Fact]
    public void LoginComSenhaErradaEEmailInexistenteTemAMesmaMensagem()
    {
        _usuarios.Add(new Usuario { Id = 1, Nome = "Enzo", Email = "enzo@setrem.edu.br", SenhaHash = "hash:senha123" });

        var senhaErrada = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Autenticar(new LoginRequest { Email = "enzo@setrem.edu.br", Senha = "errada" }));
        var emailInexistente = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Autenticar(new LoginRequest { Email = "ninguem@setrem.edu.br", Senha = "senha123" }));

        Assert.Equal(senhaErrada.Message, emailInexistente.Message);
    }

    [Fact]
    public void LoginValidoDevolveUsuarioEAuth()
    {
        _usuarios.Add(new Usuario { Id = 4, Nome = "Enzo", Email = "enzo@setrem.edu.br", SenhaHash = "hash:senha123" });

        var resultado = _service.Autenticar(new LoginRequest { Email = " ENZO@setrem.edu.br ", Senha = "senha123" });

        Assert.Equal(4, resultado.Auth.IdUsuario);
        Assert.Equal("Enzo", resultado.User.Nome);
    }

    [Fact]
    public void UsuarioAtualInexistenteLancaNaoAutenticado()
    {
        Assert.Throws<NaoAutenticadoException>(() => _service.ObterUsuarioAtual(new AuthData(123)));
    }
}
