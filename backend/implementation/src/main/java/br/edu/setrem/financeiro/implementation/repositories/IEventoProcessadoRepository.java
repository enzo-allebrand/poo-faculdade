package br.edu.setrem.financeiro.implementation.repositories;

import br.edu.setrem.financeiro.domain.entities.EventoProcessado;

import java.util.Optional;

/**
 * Contrato de persistência para controle de idempotência e status de eventos Kafka.
 */
public interface IEventoProcessadoRepository {
    boolean existePorCorrelationId(String correlationId);
    Optional<EventoProcessado> buscarPorCorrelationIdEUsuario(String correlationId, Long usuarioId);
    void registrar(EventoProcessado evento);
}
