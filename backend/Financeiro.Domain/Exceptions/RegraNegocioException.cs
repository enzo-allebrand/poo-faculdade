namespace Financeiro.Domain.Exceptions;

// Validação ou violação de regra de negócio. Mensagem escrita para o usuário: a API responde HTTP 400 com { "message": ... } e não registra no log de erros.
public class RegraNegocioException : Exception
{
    public RegraNegocioException(string message) : base(message)
    {
    }
}
