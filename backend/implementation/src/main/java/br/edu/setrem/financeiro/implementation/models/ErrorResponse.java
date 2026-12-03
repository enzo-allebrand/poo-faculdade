package br.edu.setrem.financeiro.implementation.models;

import java.util.List;

/**
 * Payload padronizado de erro retornado pela API REST.
 */
public record ErrorResponse(String message, List<String> errors) {

    public ErrorResponse(String message) {
        this(message, null);
    }
}
