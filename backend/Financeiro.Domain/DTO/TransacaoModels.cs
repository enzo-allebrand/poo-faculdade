using System.ComponentModel.DataAnnotations;
using Financeiro.Domain.Entities;

namespace Financeiro.Domain.DTO;

public class TransacaoRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Descrição é obrigatória")]
    [StringLength(500, ErrorMessage = "Descrição deve ter no máximo 500 caracteres")]
    public string Descricao { get; set; } = string.Empty;

    [Required(ErrorMessage = "Valor é obrigatório")]
    [Range(typeof(decimal), "0.01", "9999999999.99", ParseLimitsInInvariantCulture = true, ErrorMessage = "Valor deve ser maior que zero")]
    public decimal? Valor { get; set; }

    [Required(AllowEmptyStrings = false, ErrorMessage = "Tipo é obrigatório")]
    [RegularExpression("^[RD]$", ErrorMessage = "Tipo deve ser 'R' (Receita) ou 'D' (Despesa)")]
    public string Tipo { get; set; } = string.Empty;

    public DateTime? Datatransacao { get; set; }

    [Required(ErrorMessage = "Conta é obrigatória")]
    public int? ContaId { get; set; }

    [Required(ErrorMessage = "Categoria é obrigatória")]
    public int? CategoriaId { get; set; }
}

public class TransferenciaDTO
{
    [Required(ErrorMessage = "Conta de origem é obrigatória")]
    public int? ContaOrigemId { get; set; }

    [Required(ErrorMessage = "Conta de destino é obrigatória")]
    public int? ContaDestinoId { get; set; }

    public int? CategoriaId { get; set; }

    [Required(ErrorMessage = "Valor é obrigatório")]
    [Range(typeof(decimal), "0.01", "9999999999.99", ParseLimitsInInvariantCulture = true, ErrorMessage = "Valor deve ser maior que zero")]
    public decimal? Valor { get; set; }

    [StringLength(500, ErrorMessage = "Descrição deve ter no máximo 500 caracteres")]
    public string? Descricao { get; set; }

    public DateTime? Datatransacao { get; set; }
}

// Filtros de Transacao/findAll (query string). Datas em yyyy-MM-dd (dia inteiro) ou data/hora ISO.
public record TransacaoFiltro(int? ContaId, int? CategoriaId, string? Tipo, string? DataInicio, string? DataFim, string? Busca);

public record TransacaoResponseDTO(
    int Id,
    string Descricao,
    decimal Valor,
    string Tipo,
    DateTime Datatransacao,
    string? TransferenciaId,
    int ContaId,
    string? ContaDescricao,
    int CategoriaId,
    string? CategoriaDescricao)
{
    public static TransacaoResponseDTO De(Transacao t)
        => new(t.Id, t.Descricao, t.Valor, t.Tipo.ToString(), t.Datatransacao, t.TransferenciaId,
            t.ContaId, t.Conta?.Descricao, t.CategoriaId, t.Categoria?.Descricao);
}

// Resposta 202 dos lançamentos/transferências: a gravação acontece depois, no consumidor Kafka.
public record EventoEnfileiradoDTO(string Status, string CorrelationId, string Message);
