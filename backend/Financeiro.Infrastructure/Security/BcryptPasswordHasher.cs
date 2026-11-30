using Financeiro.Domain.Interfaces.Application;

namespace Financeiro.Infrastructure.Security;

// BCrypt (fator 10, mesmo custo padrão da versão Java). Verifica hashes $2a$/$2b$/$2y$, então usuários
// cadastrados pela versão Java continuam entrando com a mesma senha.
public class BcryptPasswordHasher : IPasswordHasher
{
    private const int Custo = 10;

    public string Hash(string senhaPura)
        => BCrypt.Net.BCrypt.HashPassword(senhaPura, Custo);

    public bool Verificar(string senhaPura, string senhaHash)
    {
        if (string.IsNullOrEmpty(senhaHash))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(senhaPura, senhaHash);
        }
        catch (Exception)
        {
            // Hash corrompido/truncado no banco (SaltParseException, ArgumentOutOfRangeException...): login recusado (401), não erro 500.
            return false;
        }
    }
}
