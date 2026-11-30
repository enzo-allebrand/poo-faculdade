using System.ComponentModel.DataAnnotations;

namespace Financeiro.Domain.DTO;

public class ContaRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Descrição da conta é obrigatória")]
    [StringLength(150, ErrorMessage = "Descrição deve ter no máximo 150 caracteres")]
    public string Descricao { get; set; } = string.Empty;

    public decimal? SaldoInicial { get; set; }
}

public record ContaSaldoDTO(int Id, string Descricao, decimal SaldoInicial, decimal TotalReceitas, decimal TotalDespesas, decimal SaldoAtual);
