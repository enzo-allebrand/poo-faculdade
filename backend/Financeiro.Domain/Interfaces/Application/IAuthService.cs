using Financeiro.Domain.DTO.Auth;

namespace Financeiro.Domain.Interfaces.Application;

public interface IAuthService
{
    AuthResultado Registrar(RegisterRequest request);
    AuthResultado Autenticar(LoginRequest request);
    UserResponse ObterUsuarioAtual(AuthData auth);
}
