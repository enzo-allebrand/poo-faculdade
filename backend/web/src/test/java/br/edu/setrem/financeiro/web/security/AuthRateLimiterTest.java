package br.edu.setrem.financeiro.web.security;

import br.edu.setrem.financeiro.implementation.exceptions.MuitasRequisicoesException;
import org.junit.jupiter.api.Test;

import static org.junit.jupiter.api.Assertions.assertDoesNotThrow;
import static org.junit.jupiter.api.Assertions.assertThrows;

/**
 * Valida o limite de taxa de requisições nos endpoints de autenticação.
 */
class AuthRateLimiterTest {

    @Test
    void bloqueiaAposExcederLimitePorIp() {
        AuthRateLimiter limiter = new AuthRateLimiter();
        limiter.enabled = true;
        limiter.loginLimit = 3;
        limiter.registerLimit = 2;

        assertDoesNotThrow(() -> limiter.verificarChave("login", "10.0.0.1"));
        assertDoesNotThrow(() -> limiter.verificarChave("login", "10.0.0.1"));
        assertDoesNotThrow(() -> limiter.verificarChave("login", "10.0.0.1"));
        assertThrows(MuitasRequisicoesException.class, () -> limiter.verificarChave("login", "10.0.0.1"));

        // Outro IP continua liberado
        assertDoesNotThrow(() -> limiter.verificarChave("login", "10.0.0.2"));

        // Registro tem limite próprio
        assertDoesNotThrow(() -> limiter.verificarChave("register", "10.0.0.1"));
        assertDoesNotThrow(() -> limiter.verificarChave("register", "10.0.0.1"));
        assertThrows(MuitasRequisicoesException.class, () -> limiter.verificarChave("register", "10.0.0.1"));
    }
}
