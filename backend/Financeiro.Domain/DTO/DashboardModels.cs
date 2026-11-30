namespace Financeiro.Domain.DTO;

public record DashboardResumoDTO(
    decimal SaldoGeral,
    decimal TotalReceitas,
    decimal TotalDespesas,
    IReadOnlyList<ContaSaldoDTO> Contas,
    IReadOnlyList<TransacaoResponseDTO> UltimasTransacoes);
