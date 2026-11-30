using Financeiro.Domain.DTO;

namespace Financeiro.Domain.Interfaces.Application;

// Registro de erros inesperados no log da API (ILogger) com um código devolvido ao usuário. Nunca lança.
public interface ILogErroService
{
    string Registrar(Exception ex, ContextoErro contexto);
}
