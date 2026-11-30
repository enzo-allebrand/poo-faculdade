namespace Financeiro.Domain.DTO;

// Dados da requisição registrados junto com o erro (montado pelo ErroApi).
public class ContextoErro
{
    public int? UsuarioId { get; set; }
    public string? Ip { get; set; }
    public string? Metodo { get; set; }
    public string? Rota { get; set; }
    public IDictionary<string, object?>? Parametros { get; set; }
}
