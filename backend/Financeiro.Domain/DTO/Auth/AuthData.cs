using Financeiro.Domain.Exceptions;

namespace Financeiro.Domain.DTO.Auth;

// Usuário autenticado, lido do JWT validado (cookie HttpOnly). Os services recebem o AuthData: o id do
// usuário vem sempre do token, nunca do corpo da requisição.
public class AuthData
{
    public int IdUsuario { get; }

    public AuthData(int idUsuario)
    {
        IdUsuario = idUsuario;
    }

    // Claim "sub" do token: só o id (sem e-mail/nome no token).
    public string ToTokenSubject()
        => IdUsuario.ToString();

    public static AuthData Parse(string? sub)
    {
        if (!int.TryParse(sub, out var id) || id <= 0)
        {
            throw new NaoAutenticadoException("Usuário não autenticado.");
        }

        return new AuthData(id);
    }
}
