namespace Financeiro.Domain.Entities;

// Conta financeira do usuário (tabela "conta"). O saldo atual é calculado: saldo inicial + receitas - despesas.
public class Conta
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }
    public int UsuarioId { get; set; }
}
