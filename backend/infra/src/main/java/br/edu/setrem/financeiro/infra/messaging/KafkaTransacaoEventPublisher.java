package br.edu.setrem.financeiro.infra.messaging;

import br.edu.setrem.financeiro.implementation.exceptions.ServicoIndisponivelException;
import br.edu.setrem.financeiro.implementation.models.TransacaoKafkaEvent;
import br.edu.setrem.financeiro.implementation.services.ITransacaoEventPublisher;
import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import io.smallrye.reactive.messaging.kafka.api.OutgoingKafkaRecordMetadata;
import jakarta.enterprise.context.ApplicationScoped;
import jakarta.inject.Inject;
import org.eclipse.microprofile.config.inject.ConfigProperty;
import org.eclipse.microprofile.reactive.messaging.Channel;
import org.eclipse.microprofile.reactive.messaging.Emitter;
import org.eclipse.microprofile.reactive.messaging.Message;
import org.eclipse.microprofile.reactive.messaging.OnOverflow;
import org.jboss.logging.Logger;

import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;

/**
 * Produtor Kafka com confirmação de entrega (ack), chave por usuário e proteção contra falha do broker.
 */
@ApplicationScoped
public class KafkaTransacaoEventPublisher implements ITransacaoEventPublisher {

    private static final Logger LOG = Logger.getLogger(KafkaTransacaoEventPublisher.class);

    @Inject
    @Channel("transacoes-out")
    @OnOverflow(value = OnOverflow.Strategy.BUFFER, bufferSize = 512)
    Emitter<String> emitter;

    @Inject
    ObjectMapper objectMapper;

    @ConfigProperty(name = "app.kafka.publish-timeout-seconds", defaultValue = "5")
    long publishTimeoutSeconds;

    @Override
    public void publicar(TransacaoKafkaEvent evento) {
        String payload;
        try {
            payload = objectMapper.writeValueAsString(evento);
        } catch (JsonProcessingException e) {
            throw new IllegalStateException("Falha ao serializar evento de transação para o Kafka.", e);
        }

        CompletableFuture<Void> ackFuture = new CompletableFuture<>();
        OutgoingKafkaRecordMetadata<String> metadata = OutgoingKafkaRecordMetadata.<String>builder()
                .withKey(String.valueOf(evento.usuarioId()))
                .build();

        Message<String> message = Message.of(payload)
                .addMetadata(metadata)
                .withAck(() -> {
                    ackFuture.complete(null);
                    return CompletableFuture.completedFuture(null);
                })
                .withNack(reason -> {
                    ackFuture.completeExceptionally(reason);
                    return CompletableFuture.completedFuture(null);
                });

        try {
            emitter.send(message);
            ackFuture.get(publishTimeoutSeconds, TimeUnit.SECONDS);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            LOG.errorf(e, "Interrompido ao aguardar confirmação do Kafka (correlationId=%s, operacao=%s)",
                    evento.correlationId(), evento.operacao());
            throw new ServicoIndisponivelException("Serviço de mensageria temporariamente indisponível. Tente novamente.");
        } catch (TimeoutException | ExecutionException | IllegalStateException e) {
            LOG.errorf(e, "Falha ao publicar evento no Kafka (correlationId=%s, operacao=%s)",
                    evento.correlationId(), evento.operacao());
            throw new ServicoIndisponivelException("Serviço de mensageria temporariamente indisponível. Tente novamente.");
        }
    }
}
