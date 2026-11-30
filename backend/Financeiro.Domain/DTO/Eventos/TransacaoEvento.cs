namespace Financeiro.Domain.DTO.Eventos;

// Evento publicado no tópico Kafka "financeiro-transacoes" e processado pelo consumidor para gravar
// lançamentos e transferências. JSON em camelCase (mesmo formato do evento da versão Java).
public record TransacaoEvento(
    string CorrelationId,
    string Operacao,
    int UsuarioId,
    string Descricao,
    decimal Valor,
    string? Tipo,
    DateTime Datatransacao,
    int? ContaId,
    int? CategoriaId,
    int? ContaOrigemId,
    int? ContaDestinoId,
    string? TransferenciaId)
{
    public const string OperacaoLancamento = "LANCAMENTO";
    public const string OperacaoTransferencia = "TRANSFERENCIA";
}
