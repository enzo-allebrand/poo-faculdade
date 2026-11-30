using System.ComponentModel.DataAnnotations;

namespace Financeiro.Domain.DTO;

public class CategoriaRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Descrição da categoria é obrigatória")]
    [StringLength(150, ErrorMessage = "Descrição deve ter no máximo 150 caracteres")]
    public string Descricao { get; set; } = string.Empty;

    [RegularExpression("^[RDA]$", ErrorMessage = "Tipo da categoria deve ser 'R', 'D' ou 'A'")]
    public string? Tipo { get; set; }
}

public record CategoriaDTO(int Id, string Descricao, string Tipo);
