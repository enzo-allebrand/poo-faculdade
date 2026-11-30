using System.Text.Json.Serialization;

namespace Financeiro.Domain.DTO;

// Corpo das respostas de erro: { "message": ... } (formato que o front já lê), mais o código do log em
// erro inesperado e a lista de campos inválidos na validação.
public class RetornoErro
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("codigoErro")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CodigoErro { get; set; }

    [JsonPropertyName("violations")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CampoInvalido>? Violations { get; set; }

    public RetornoErro()
    {
    }

    public RetornoErro(string message)
    {
        Message = message;
    }
}

public record CampoInvalido(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("message")] string Message);
