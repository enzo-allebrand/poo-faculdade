package br.edu.setrem.financeiro.domain.entities;

import java.time.LocalDateTime;

/**
 * Registro de idempotência e resultado de processamento de eventos Kafka.
 */
public class EventoProcessado {

    public static final String STATUS_PENDENTE = "PENDENTE";
    public static final String STATUS_PROCESSADO = "PROCESSADO";
    public static final String STATUS_ERRO = "ERRO";

    private String correlationId;
    private Long usuarioId;
    private String operacao;
    private String status;
    private String mensagem;
    private LocalDateTime processadoEm;

    public EventoProcessado() {
    }

    public EventoProcessado(String correlationId, Long usuarioId, String operacao, String status, String mensagem, LocalDateTime processadoEm) {
        this.correlationId = correlationId;
        this.usuarioId = usuarioId;
        this.operacao = operacao;
        this.status = status;
        this.mensagem = mensagem;
        this.processadoEm = processadoEm;
    }

    public String getCorrelationId() { return correlationId; }
    public void setCorrelationId(String correlationId) { this.correlationId = correlationId; }

    public Long getUsuarioId() { return usuarioId; }
    public void setUsuarioId(Long usuarioId) { this.usuarioId = usuarioId; }

    public String getOperacao() { return operacao; }
    public void setOperacao(String operacao) { this.operacao = operacao; }

    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }

    public String getMensagem() { return mensagem; }
    public void setMensagem(String mensagem) { this.mensagem = mensagem; }

    public LocalDateTime getProcessadoEm() { return processadoEm; }
    public void setProcessadoEm(LocalDateTime processadoEm) { this.processadoEm = processadoEm; }
}
