package br.edu.setrem.financeiro.infra.messaging;

import br.edu.setrem.financeiro.implementation.exceptions.AppException;
import br.edu.setrem.financeiro.implementation.models.TransacaoKafkaEvent;
import br.edu.setrem.financeiro.implementation.repositories.IEventoProcessadoRepository;
import br.edu.setrem.financeiro.implementation.services.ITransacaoService;
import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import io.smallrye.reactive.messaging.annotations.Blocking;
import jakarta.enterprise.context.ApplicationScoped;
import jakarta.inject.Inject;
import org.eclipse.microprofile.reactive.messaging.Incoming;
import org.hibernate.exception.ConstraintViolationException;
import org.hibernate.exception.DataException;
import org.jboss.logging.Logger;

/**
 * Consumidor Kafka que persiste eventos no PostgreSQL, distingue erros permanentes de transitórios
 * e evita exposição de dados sensíveis nos logs.
 */
@ApplicationScoped
public class KafkaTransacaoConsumer {

    private static final Logger LOG = Logger.getLogger(KafkaTransacaoConsumer.class);
    private static final int MAX_RETRIES = 3;

    @Inject
    ITransacaoService transacaoService;

    @Inject
    IEventoProcessadoRepository eventoProcessadoRepository;

    @Inject
    ObjectMapper objectMapper;

    @Incoming("transacoes-in")
    @Blocking
    public void consumir(String payload) {
        TransacaoKafkaEvent evento;
        try {
            evento = objectMapper.readValue(payload, TransacaoKafkaEvent.class);
        } catch (JsonProcessingException e) {
            LOG.errorf(e, "Evento Kafka com JSON inválido; encaminhando para DLQ.");
            throw new IllegalArgumentException("Payload Kafka inválido.", e);
        }

        if (evento == null || evento.correlationId() == null) {
            LOG.warn("Evento Kafka sem correlationId ignorado.");
            return;
        }

        int tentativa = 0;
        while (true) {
            tentativa++;
            try {
                transacaoService.processarEvento(evento);
                return;
            } catch (AppException e) {
                LOG.warnf("Erro de negócio ao processar evento Kafka (correlationId=%s, operacao=%s): %s",
                        evento.correlationId(), evento.operacao(), e.getMessage());
                transacaoService.registrarFalhaEvento(
                        evento.correlationId(), evento.usuarioId(), evento.operacao(), e.getMessage());
                return;
            } catch (Exception e) {
                if (isPermanentDataError(e)) {
                    if (eventoProcessadoRepository.existePorCorrelationId(evento.correlationId())) {
                        LOG.debugf("Evento Kafka duplicado ignorado por restrição única (correlationId=%s, operacao=%s)",
                                evento.correlationId(), evento.operacao());
                        return;
                    }
                    LOG.errorf(e, "Erro permanente de persistência ao processar evento Kafka (correlationId=%s, operacao=%s)",
                            evento.correlationId(), evento.operacao());
                    transacaoService.registrarFalhaEvento(
                            evento.correlationId(),
                            evento.usuarioId(),
                            evento.operacao(),
                            "Dados inválidos ou recurso vinculado não encontrado durante a gravação."
                    );
                    return;
                }

                if (tentativa >= MAX_RETRIES) {
                    LOG.errorf(e, "Falha transitória persistente após %d tentativas (correlationId=%s, operacao=%s); encaminhando para DLQ.",
                            tentativa, evento.correlationId(), evento.operacao());
                    throw e instanceof RuntimeException re ? re : new IllegalStateException("Falha ao processar evento Kafka.", e);
                }

                LOG.warnf("Falha transitória na tentativa %d/%d (correlationId=%s, operacao=%s): %s",
                        tentativa, MAX_RETRIES, evento.correlationId(), evento.operacao(), e.getClass().getSimpleName());
                aguardarBackoff(tentativa);
            }
        }
    }

    private boolean isPermanentDataError(Throwable error) {
        Throwable cursor = error;
        while (cursor != null) {
            if (cursor instanceof ConstraintViolationException
                    || cursor instanceof DataException
                    || cursor instanceof IllegalArgumentException) {
                return true;
            }
            cursor = cursor.getCause();
        }
        return false;
    }

    private void aguardarBackoff(int tentativa) {
        try {
            Thread.sleep(300L * (1L << (tentativa - 1)));
        } catch (InterruptedException ie) {
            Thread.currentThread().interrupt();
        }
    }
}
