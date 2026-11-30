namespace Financeiro.Domain.Interfaces.Application;

// Hash de senha (BCrypt). Compatível com os hashes gerados pela versão Java ($2a$...).
public interface IPasswordHasher
{
    string Hash(string senhaPura);
    bool Verificar(string senhaPura, string senhaHash);
}
