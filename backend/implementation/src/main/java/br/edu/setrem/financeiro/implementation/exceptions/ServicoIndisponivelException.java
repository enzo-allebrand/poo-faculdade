package br.edu.setrem.financeiro.implementation.exceptions;

/**
 * Indica indisponibilidade temporária de infraestrutura crítica (HTTP 503).
 */
public class ServicoIndisponivelException extends AppException {

    public ServicoIndisponivelException(String message) {
        super(503, message);
    }
}
