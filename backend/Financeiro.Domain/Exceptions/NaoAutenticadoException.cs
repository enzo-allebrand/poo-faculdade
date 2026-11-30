namespace Financeiro.Domain.Exceptions;

// Credenciais inválidas ou sessão inexistente/expirada. Mensagem escrita para o usuário: a API responde HTTP 401 com { "message": ... } e não registra no log de erros.
public class NaoAutenticadoException : Exception
{
    public NaoAutenticadoException(string message) : base(message)
    {
    }
}
