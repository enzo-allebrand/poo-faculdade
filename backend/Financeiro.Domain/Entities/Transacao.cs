using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Entities;

// Transação financeira (tabela "transacao"): receita ou despesa. Uma transferência gera duas transações
// (saída na origem e entrada no destino) com o mesmo TransferenciaId. CorrelationId é o id do evento Kafka
// que gravou o registro (garante que o mesmo evento não grave duas vezes).
public class Transacao
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public TipoTransacao Tipo { get; set; }
    public DateTime Datatransacao { get; set; }
    public string? TransferenciaId { get; set; }
    public string? CorrelationId { get; set; }
    public int ContaId { get; set; }
    public Conta Conta { get; set; } = null!;
    public int CategoriaId { get; set; }
    public Categoria Categoria { get; set; } = null!;
    public int UsuarioId { get; set; }
}
