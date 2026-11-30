using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;

namespace Financeiro.Application.Services;

// Cadastro e login. O token/cookie é emitido pela controller a partir do AuthData devolvido.
public class AuthService : IAuthService
{
    private const string MensagemCredenciaisInvalidas = "E-mail ou senha inválidos.";

    private static readonly (string Descricao, TipoCategoria Tipo)[] CategoriasPadrao =
    [
        ("Salário", TipoCategoria.R),
        ("Freelance", TipoCategoria.R),
        ("Alimentação", TipoCategoria.D),
        ("Moradia", TipoCategoria.D),
        ("Transporte", TipoCategoria.D),
        ("Lazer", TipoCategoria.D),
        ("Transferência", TipoCategoria.A)
    ];

    private readonly IRepositoryBase<Usuario> _usuarioRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;

    public AuthService(
        IRepositoryBase<Usuario> usuarioRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork)
    {
        _usuarioRepository = usuarioRepository;
        _categoriaRepository = categoriaRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
    }

    public AuthResultado Registrar(RegisterRequest request)
    {
        var emailNormalizado = request.Email.Trim().ToLowerInvariant();

        if (_usuarioRepository.Query(x => x.Email == emailNormalizado).Any())
        {
            throw new ConflitoException("Já existe um usuário cadastrado com este e-mail.");
        }

        // Hash (BCrypt, ~100 ms) antes de abrir a transação: não segura conexão do pool enquanto calcula.
        var senhaHash = _passwordHasher.Hash(request.Senha);

        var usuario = _unitOfWork.ExecuteInTransaction(() =>
        {
            var novo = new Usuario
            {
                Nome = request.Nome.Trim(),
                Email = emailNormalizado,
                SenhaHash = senhaHash
            };
            _usuarioRepository.Insert(novo);

            _categoriaRepository.InsertRange(CategoriasPadrao.Select(c => new Categoria
            {
                Descricao = c.Descricao,
                Tipo = c.Tipo,
                UsuarioId = novo.Id
            }).ToList());

            return novo;
        });

        return new AuthResultado(new AuthData(usuario.Id), ParaResposta(usuario));
    }

    public AuthResultado Autenticar(LoginRequest request)
    {
        var emailNormalizado = request.Email.Trim().ToLowerInvariant();

        // Mesma mensagem para e-mail inexistente e senha errada (não revela quais e-mails têm conta).
        var usuario = _usuarioRepository.Query(x => x.Email == emailNormalizado).FirstOrDefault()
                      ?? throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);

        if (!_passwordHasher.Verificar(request.Senha, usuario.SenhaHash))
        {
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        return new AuthResultado(new AuthData(usuario.Id), ParaResposta(usuario));
    }

    public UserResponse ObterUsuarioAtual(AuthData auth)
    {
        var usuario = _usuarioRepository.Query(x => x.Id == auth.IdUsuario).FirstOrDefault()
                      ?? throw new NaoAutenticadoException("Usuário não encontrado.");

        return ParaResposta(usuario);
    }

    private static UserResponse ParaResposta(Usuario usuario)
        => new(usuario.Id, usuario.Nome, usuario.Email);
}
