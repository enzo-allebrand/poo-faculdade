using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.DTO.Eventos;

namespace Financeiro.Domain.Interfaces.Application;

public interface ITransacaoService
{
    IReadOnlyList<TransacaoResponseDTO> ListarFiltradas(AuthData auth, TransacaoFiltro filtro);
    EventoEnfileiradoDTO SolicitarLancamento(AuthData auth, TransacaoRequest request);
    EventoEnfileiradoDTO SolicitarTransferencia(AuthData auth, TransferenciaDTO request);
    TransacaoResponseDTO Atualizar(AuthData auth, int transacaoId, TransacaoRequest request);
    void Excluir(AuthData auth, int transacaoId, bool excluirPar);

    // Chamado pelo consumidor Kafka. Idempotente: evento já gravado (mesmo CorrelationId) é ignorado.
    void ProcessarEvento(TransacaoEvento evento);
}
