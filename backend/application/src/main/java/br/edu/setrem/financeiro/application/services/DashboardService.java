package br.edu.setrem.financeiro.application.services;

import br.edu.setrem.financeiro.domain.entities.Conta;
import br.edu.setrem.financeiro.domain.enums.TipoTransacaoEnum;
import br.edu.setrem.financeiro.implementation.models.ContaModels;
import br.edu.setrem.financeiro.implementation.models.DashboardModels;
import br.edu.setrem.financeiro.implementation.models.TransacaoModels;
import br.edu.setrem.financeiro.implementation.repositories.IContaRepository;
import br.edu.setrem.financeiro.implementation.repositories.ITransacaoRepository;
import br.edu.setrem.financeiro.implementation.services.IDashboardService;
import jakarta.enterprise.context.ApplicationScoped;
import jakarta.inject.Inject;

import java.math.BigDecimal;
import java.util.List;

/**
 * Monta o resumo financeiro da tela inicial com saldo geral, por conta e últimas movimentações.
 */
@ApplicationScoped
public class DashboardService implements IDashboardService {

    private final IContaRepository contaRepository;
    private final ITransacaoRepository transacaoRepository;

    @Inject
    public DashboardService(IContaRepository contaRepository, ITransacaoRepository transacaoRepository) {
        this.contaRepository = contaRepository;
        this.transacaoRepository = transacaoRepository;
    }

    @Override
    public DashboardModels.DashboardResumoDTO montarResumo(Long usuarioId) {
        List<Conta> contasEntidades = contaRepository.listarPorUsuario(usuarioId);
        List<ITransacaoRepository.SaldoContaAgregado> agregados = transacaoRepository.agregarSaldosPorUsuario(usuarioId);
        List<ContaModels.ContaSaldoDTO> contas = ContaService.montarSaldos(contasEntidades, agregados);

        BigDecimal saldoGeral = BigDecimal.ZERO;
        for (ContaModels.ContaSaldoDTO conta : contas) {
            saldoGeral = saldoGeral.add(conta.saldoAtual());
        }

        // Totais gerais de receitas e despesas excluem transferências entre contas
        BigDecimal totalReceitas = BigDecimal.ZERO;
        BigDecimal totalDespesas = BigDecimal.ZERO;
        for (ITransacaoRepository.SaldoContaAgregado agg : agregados) {
            if (agg.transferencia() || agg.total() == null) {
                continue;
            }
            if (TipoTransacaoEnum.R.name().equals(agg.tipo())) {
                totalReceitas = totalReceitas.add(agg.total());
            } else if (TipoTransacaoEnum.D.name().equals(agg.tipo())) {
                totalDespesas = totalDespesas.add(agg.total());
            }
        }

        List<TransacaoModels.TransacaoResponseDTO> ultimas = transacaoRepository
                .listarUltimasPorUsuario(usuarioId, 8)
                .stream()
                .map(TransacaoModels.TransacaoResponseDTO::from)
                .toList();

        return new DashboardModels.DashboardResumoDTO(saldoGeral, totalReceitas, totalDespesas, contas, ultimas);
    }
}
