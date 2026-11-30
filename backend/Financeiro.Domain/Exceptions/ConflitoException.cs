namespace Financeiro.Domain.Exceptions;

// Duplicidade ou integridade (ex.: excluir conta com transações). Mensagem escrita para o usuário: a API responde HTTP 409 com { "message": ... } e não registra no log de erros.
public class ConflitoException : Exception
{
    public ConflitoException(string message) : base(message)
    {
    }
}
