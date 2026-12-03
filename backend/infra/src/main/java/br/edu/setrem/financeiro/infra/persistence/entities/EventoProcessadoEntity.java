package br.edu.setrem.financeiro.infra.persistence.entities;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Index;
import jakarta.persistence.Table;

import java.time.LocalDateTime;

/**
 * Entidade JPA para controle de idempotência e status de processamento de eventos Kafka.
 */
@Entity
@Table(name = "evento_processado", indexes = {
        @Index(name = "idx_evento_processado_usuario", columnList = "usuario_id")
})
public class EventoProcessadoEntity {

    @Id
    @Column(name = "correlation_id", length = 64, nullable = false)
    public String correlationId;

    @Column(name = "usuario_id", nullable = false)
    public Long usuarioId;

    @Column(nullable = false, length = 32)
    public String operacao;

    @Column(nullable = false, length = 20)
    public String status;

    @Column(length = 500)
    public String mensagem;

    @Column(name = "processado_em", nullable = false)
    public LocalDateTime processadoEm;
}
