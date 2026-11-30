namespace Financeiro.Domain.Exceptions;

// Recurso inexistente ou que não pertence ao usuário. Mensagem escrita para o usuário: a API responde HTTP 404 com { "message": ... } e não registra no log de erros.
public class RecursoNaoEncontradoException : Exception
{
    public RecursoNaoEncontradoException(string message) : base(message)
    {
    }
}
