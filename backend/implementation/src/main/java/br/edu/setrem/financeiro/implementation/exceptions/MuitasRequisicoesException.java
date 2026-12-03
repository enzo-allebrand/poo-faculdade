package br.edu.setrem.financeiro.implementation.exceptions;

/**
 * Indica excesso de requisições em um curto intervalo (HTTP 429).
 */
public class MuitasRequisicoesException extends AppException {

    public MuitasRequisicoesException(String message) {
        super(429, message);
    }
}
