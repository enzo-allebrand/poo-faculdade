package br.edu.setrem.financeiro.infra.persistence.repositories;

import br.edu.setrem.financeiro.domain.entities.EventoProcessado;
import br.edu.setrem.financeiro.implementation.repositories.IEventoProcessadoRepository;
import br.edu.setrem.financeiro.infra.persistence.entities.EventoProcessadoEntity;
import io.quarkus.hibernate.orm.panache.PanacheRepositoryBase;
import jakarta.enterprise.context.ApplicationScoped;

import java.util.Optional;

/**
 * Repositório Panache para controle de idempotência e status de eventos Kafka.
 */
@ApplicationScoped
public class EventoProcessadoRepository implements PanacheRepositoryBase<EventoProcessadoEntity, String>, IEventoProcessadoRepository {

    @Override
    public boolean existePorCorrelationId(String correlationId) {
        return correlationId != null && findByIdOptional(correlationId).isPresent();
    }

    @Override
    public Optional<EventoProcessado> buscarPorCorrelationIdEUsuario(String correlationId, Long usuarioId) {
        return find("correlationId = ?1 and usuarioId = ?2", correlationId, usuarioId)
                .firstResultOptional()
                .map(this::toDomain);
    }

    @Override
    public void registrar(EventoProcessado evento) {
        EventoProcessadoEntity entity = new EventoProcessadoEntity();
        entity.correlationId = evento.getCorrelationId();
        entity.usuarioId = evento.getUsuarioId();
        entity.operacao = evento.getOperacao();
        entity.status = evento.getStatus();
        entity.mensagem = evento.getMensagem();
        entity.processadoEm = evento.getProcessadoEm();
        persist(entity);
        getEntityManager().flush();
    }

    private EventoProcessado toDomain(EventoProcessadoEntity entity) {
        return new EventoProcessado(
                entity.correlationId,
                entity.usuarioId,
                entity.operacao,
                entity.status,
                entity.mensagem,
                entity.processadoEm
        );
    }
}
