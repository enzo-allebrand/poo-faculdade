package br.edu.setrem.financeiro.application.services;

import br.edu.setrem.financeiro.domain.entities.Categoria;
import br.edu.setrem.financeiro.domain.entities.Conta;
import br.edu.setrem.financeiro.domain.entities.EventoProcessado;
import br.edu.setrem.financeiro.domain.entities.Transacao;
import br.edu.setrem.financeiro.domain.enums.TipoCategoriaEnum;
import br.edu.setrem.financeiro.domain.enums.TipoTransacaoEnum;
import br.edu.setrem.financeiro.implementation.exceptions.RecursoNaoEncontradoException;
import br.edu.setrem.financeiro.implementation.exceptions.RegraNegocioException;
import br.edu.setrem.financeiro.implementation.models.CategoriaModels;
import br.edu.setrem.financeiro.implementation.models.DashboardModels;
import br.edu.setrem.financeiro.implementation.models.TransacaoKafkaEvent;
import br.edu.setrem.financeiro.implementation.models.TransacaoModels;
import br.edu.setrem.financeiro.implementation.repositories.ICategoriaRepository;
import br.edu.setrem.financeiro.implementation.repositories.IContaRepository;
import br.edu.setrem.financeiro.implementation.repositories.IEventoProcessadoRepository;
import br.edu.setrem.financeiro.implementation.repositories.ITransacaoRepository;
import br.edu.setrem.financeiro.implementation.services.ITransacaoEventPublisher;
import org.junit.jupiter.api.Test;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;

import static org.junit.jupiter.api.Assertions.*;

/**
 * Testes unitários puros da camada Application sem depender de banco ou Kafka.
 */
class TransacaoServiceTest {

    @Test
    void naoPermiteTransferenciaEntreAMesmaConta() {
        TransacaoService service = criarService(new ArrayList<>(), new ArrayList<>(), new HashMap<>(), TipoCategoriaEnum.A);
        TransacaoModels.TransferenciaDTO dto = new TransacaoModels.TransferenciaDTO(
                1L, 1L, null, new BigDecimal("100.00"), "Teste", LocalDateTime.now()
        );

        assertThrows(RegraNegocioException.class, () -> service.solicitarTransferencia(10L, dto));
    }

    @Test
    void enfileiraLancamentoEProcessaEventoComIdempotenciaMesmoAposExclusao() {
        List<TransacaoKafkaEvent> eventosPublicados = new ArrayList<>();
        List<Transacao> bancoMemoria = new ArrayList<>();
        Map<String, EventoProcessado> eventosProcessados = new HashMap<>();
        TransacaoService service = criarService(eventosPublicados, bancoMemoria, eventosProcessados, TipoCategoriaEnum.D);

        TransacaoModels.EventoEnfileiradoDTO res = service.solicitarLancamento(
                10L,
                new TransacaoModels.TransacaoRequest("Almoço", new BigDecimal("45.00"), "D", LocalDateTime.now(), 1L, 2L)
        );

        assertEquals("ENFILEIRADO", res.status());
        assertEquals(1, eventosPublicados.size());

        // Processa o mesmo evento duas vezes para validar idempotência
        service.processarEvento(eventosPublicados.get(0));
        service.processarEvento(eventosPublicados.get(0));
        assertEquals(1, bancoMemoria.size());
        assertEquals("Almoço", bancoMemoria.get(0).getDescricao());
        assertEquals(EventoProcessado.STATUS_PROCESSADO, service.consultarStatusEvento(10L, res.correlationId()).status());

        // Mesmo após excluir a transação do banco, replay do mesmo correlationId não recria o registro (KAF-04)
        bancoMemoria.clear();
        service.processarEvento(eventosPublicados.get(0));
        assertEquals(0, bancoMemoria.size());
    }

    @Test
    void rejeitaCategoriaIncompativelComTipoDaTransacao() {
        TransacaoService service = criarService(new ArrayList<>(), new ArrayList<>(), new HashMap<>(), TipoCategoriaEnum.D);

        TransacaoModels.TransacaoRequest receitaComCatDespesa = new TransacaoModels.TransacaoRequest(
                "Salário", new BigDecimal("1000.00"), "R", LocalDateTime.now(), 1L, 2L
        );

        assertThrows(RegraNegocioException.class, () -> service.solicitarLancamento(10L, receitaComCatDespesa));
    }

    @Test
    void bloqueiaEdicaoDeTransferencia() {
        List<Transacao> bancoMemoria = new ArrayList<>();
        Transacao transf = new Transacao();
        transf.setId(99L);
        transf.setUsuarioId(10L);
        transf.setTransferenciaId("transf-uuid");
        transf.setTipo(TipoTransacaoEnum.D);
        bancoMemoria.add(transf);

        TransacaoService service = criarService(new ArrayList<>(), bancoMemoria, new HashMap<>(), TipoCategoriaEnum.A);
        TransacaoModels.TransacaoRequest req = new TransacaoModels.TransacaoRequest(
                "Tentativa edição", new BigDecimal("500.00"), "R", LocalDateTime.now(), 1L, 2L
        );

        assertThrows(RegraNegocioException.class, () -> service.atualizar(10L, 99L, req));
    }

    @Test
    void revalidaPropriedadeNoConsumidorERecortaDescricaoLongaEmTransferencia() {
        List<Transacao> bancoMemoria = new ArrayList<>();
        Map<String, EventoProcessado> eventosProcessados = new HashMap<>();
        TransacaoService service = criarService(new ArrayList<>(), bancoMemoria, eventosProcessados, TipoCategoriaEnum.A);

        // Evento de lançamento com conta inexistente (usuário diferente) falha no consumidor (NEG-05)
        TransacaoKafkaEvent eventoInvalido = new TransacaoKafkaEvent(
                "corr-invalido", TransacaoKafkaEvent.OPERACAO_LANCAMENTO, 999L, "Invasão",
                new BigDecimal("10.00"), "D", LocalDateTime.now(), 1L, 2L, null, null, null
        );
        assertThrows(RecursoNaoEncontradoException.class, () -> service.processarEvento(eventoInvalido));

        // Transferência com descrição longa é truncada defensivamente para <= 500 caracteres (VAL-01)
        String descLonga = "A".repeat(495);
        TransacaoKafkaEvent eventoTransf = new TransacaoKafkaEvent(
                "corr-transf-longa", TransacaoKafkaEvent.OPERACAO_TRANSFERENCIA, 10L, descLonga,
                new BigDecimal("50.00"), null, LocalDateTime.now(), null, 2L, 1L, 2L, "t-1"
        );
        service.processarEvento(eventoTransf);

        assertEquals(2, bancoMemoria.size());
        assertTrue(bancoMemoria.get(0).getDescricao().length() <= 500);
        assertTrue(bancoMemoria.get(1).getDescricao().length() <= 500);
    }

    @Test
    void dashboardExcluiTransferenciasDosTotaisGeraisEMantemSaldoPorConta() {
        IContaRepository contaRepo = new IContaRepository() {
            @Override public List<Conta> listarPorUsuario(Long usuarioId) {
                return List.of(
                        new Conta(1L, "Banco", new BigDecimal("100.00"), usuarioId),
                        new Conta(2L, "Carteira", new BigDecimal("0.00"), usuarioId)
                );
            }
            @Override public Optional<Conta> buscarPorIdEUsuario(Long id, Long usuarioId) { return Optional.empty(); }
            @Override public Conta salvar(Conta conta) { return conta; }
            @Override public void excluir(Long id, Long usuarioId) {}
        };

        ITransacaoRepository transRepo = new ITransacaoRepository() {
            @Override public List<Transacao> listarPorUsuario(Long usuarioId) { return List.of(); }
            @Override public List<SaldoContaAgregado> agregarSaldosPorUsuario(Long usuarioId) {
                return List.of(
                        new SaldoContaAgregado(1L, "R", false, new BigDecimal("50.00")),
                        new SaldoContaAgregado(1L, "D", true, new BigDecimal("30.00")),
                        new SaldoContaAgregado(2L, "R", true, new BigDecimal("30.00"))
                );
            }
            @Override public List<Transacao> listarUltimasPorUsuario(Long usuarioId, int limite) { return List.of(); }
            @Override public List<Transacao> listarFiltradas(Long usuarioId, TransacaoModels.TransacaoFiltro f, LocalDateTime i, LocalDateTime fim) { return List.of(); }
            @Override public Optional<Transacao> buscarPorIdEUsuario(Long id, Long usuarioId) { return Optional.empty(); }
            @Override public long contarPorConta(Long contaId, Long usuarioId) { return 0; }
            @Override public long contarPorCategoria(Long categoriaId, Long usuarioId) { return 0; }
            @Override public boolean existePorCorrelationId(String correlationId) { return false; }
            @Override public boolean existePorCorrelationIdEUsuario(String correlationId, Long usuarioId) { return false; }
            @Override public Transacao salvar(Transacao transacao, String correlationId) { return transacao; }
            @Override public void salvarEmLote(List<Transacao> transacoes, String correlationId) {}
            @Override public void excluir(Long id, Long usuarioId) {}
            @Override public void excluirPorTransferencia(String transferenciaId, Long usuarioId) {}
        };

        DashboardService dashboardService = new DashboardService(new ContaService(contaRepo, transRepo), transRepo);
        DashboardModels.DashboardResumoDTO resumo = dashboardService.montarResumo(10L);

        assertEquals(0, new BigDecimal("150.00").compareTo(resumo.saldoGeral()));
        assertEquals(0, new BigDecimal("50.00").compareTo(resumo.totalReceitas()));
        assertEquals(0, BigDecimal.ZERO.compareTo(resumo.totalDespesas()));
        assertEquals(0, new BigDecimal("120.00").compareTo(resumo.contas().get(0).saldoAtual()));
        assertEquals(0, new BigDecimal("30.00").compareTo(resumo.contas().get(1).saldoAtual()));
    }

    @Test
    void atualizacaoDeCategoriaNaoMutaObjetoEmCacheQuandoValidacaoFalha() {
        Categoria emCache = new Categoria(1L, "Original", TipoCategoriaEnum.D, 10L);
        ICategoriaRepository catRepo = new ICategoriaRepository() {
            @Override public List<Categoria> listarPorUsuario(Long usuarioId) { return List.of(emCache); }
            @Override public Optional<Categoria> buscarPorIdEUsuario(Long id, Long usuarioId) { return Optional.of(emCache); }
            @Override public Optional<Categoria> buscarCategoriaTransferencia(Long usuarioId) { return Optional.empty(); }
            @Override public Categoria salvar(Categoria categoria) { return categoria; }
            @Override public void excluir(Long id, Long usuarioId) {}
        };

        CategoriaService service = new CategoriaService(catRepo, null);
        assertThrows(RegraNegocioException.class, () ->
                service.atualizar(10L, 1L, new CategoriaModels.CategoriaRequest("Alterada", "X"))
        );
        assertEquals("Original", emCache.getDescricao());
        assertEquals(TipoCategoriaEnum.D, emCache.getTipo());
    }

    private TransacaoService criarService(
            List<TransacaoKafkaEvent> eventos,
            List<Transacao> banco,
            Map<String, EventoProcessado> eventosProcessados,
            TipoCategoriaEnum tipoCategoria
    ) {
        List<String> processedIds = new ArrayList<>();

        IContaRepository contaRepo = new IContaRepository() {
            @Override public List<Conta> listarPorUsuario(Long usuarioId) { return List.of(); }
            @Override public Optional<Conta> buscarPorIdEUsuario(Long id, Long usuarioId) {
                if (!Long.valueOf(10L).equals(usuarioId)) {
                    return Optional.empty();
                }
                return Optional.of(new Conta(id, "Conta " + id, BigDecimal.ZERO, usuarioId));
            }
            @Override public Conta salvar(Conta conta) { return conta; }
            @Override public void excluir(Long id, Long usuarioId) {}
        };

        ICategoriaRepository catRepo = new ICategoriaRepository() {
            @Override public List<Categoria> listarPorUsuario(Long usuarioId) { return List.of(); }
            @Override public Optional<Categoria> buscarPorIdEUsuario(Long id, Long usuarioId) {
                if (!Long.valueOf(10L).equals(usuarioId)) {
                    return Optional.empty();
                }
                return Optional.of(new Categoria(id, "Cat " + id, tipoCategoria, usuarioId));
            }
            @Override public Optional<Categoria> buscarCategoriaTransferencia(Long usuarioId) { return Optional.empty(); }
            @Override public Categoria salvar(Categoria categoria) { return categoria; }
            @Override public void excluir(Long id, Long usuarioId) {}
        };

        ITransacaoRepository transRepo = new ITransacaoRepository() {
            @Override public List<Transacao> listarPorUsuario(Long usuarioId) { return banco; }
            @Override public List<SaldoContaAgregado> agregarSaldosPorUsuario(Long usuarioId) { return List.of(); }
            @Override public List<Transacao> listarUltimasPorUsuario(Long usuarioId, int limite) { return banco; }
            @Override public List<Transacao> listarFiltradas(Long usuarioId, TransacaoModels.TransacaoFiltro f, LocalDateTime i, LocalDateTime fim) { return banco; }
            @Override public Optional<Transacao> buscarPorIdEUsuario(Long id, Long usuarioId) {
                return banco.stream()
                        .filter(t -> id.equals(t.getId()) && usuarioId.equals(t.getUsuarioId()))
                        .findFirst();
            }
            @Override public long contarPorConta(Long contaId, Long usuarioId) { return 0; }
            @Override public long contarPorCategoria(Long categoriaId, Long usuarioId) { return 0; }
            @Override public boolean existePorCorrelationId(String correlationId) { return processedIds.contains(correlationId); }
            @Override public boolean existePorCorrelationIdEUsuario(String correlationId, Long usuarioId) { return processedIds.contains(correlationId); }
            @Override public Transacao salvar(Transacao transacao, String correlationId) {
                if (correlationId != null) {
                    processedIds.add(correlationId);
                }
                banco.add(transacao);
                return transacao;
            }
            @Override public void salvarEmLote(List<Transacao> transacoes, String correlationId) {
                if (correlationId != null) {
                    processedIds.add(correlationId);
                }
                banco.addAll(transacoes);
            }
            @Override public void excluir(Long id, Long usuarioId) {}
            @Override public void excluirPorTransferencia(String transferenciaId, Long usuarioId) {}
        };

        IEventoProcessadoRepository eventoRepo = new IEventoProcessadoRepository() {
            @Override public boolean existePorCorrelationId(String correlationId) {
                return eventosProcessados.containsKey(correlationId);
            }
            @Override public Optional<EventoProcessado> buscarPorCorrelationIdEUsuario(String correlationId, Long usuarioId) {
                EventoProcessado ev = eventosProcessados.get(correlationId);
                return (ev != null && usuarioId.equals(ev.getUsuarioId())) ? Optional.of(ev) : Optional.empty();
            }
            @Override public void registrar(EventoProcessado evento) {
                eventosProcessados.put(evento.getCorrelationId(), evento);
            }
        };

        ITransacaoEventPublisher publisher = eventos::add;
        return new TransacaoService(transRepo, contaRepo, catRepo, eventoRepo, publisher);
    }
}
