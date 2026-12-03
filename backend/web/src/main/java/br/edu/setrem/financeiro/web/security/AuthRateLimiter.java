package br.edu.setrem.financeiro.web.security;

import br.edu.setrem.financeiro.implementation.exceptions.MuitasRequisicoesException;
import com.github.benmanes.caffeine.cache.Cache;
import com.github.benmanes.caffeine.cache.Caffeine;
import io.vertx.ext.web.RoutingContext;
import jakarta.enterprise.context.ApplicationScoped;
import org.eclipse.microprofile.config.inject.ConfigProperty;

import java.time.Duration;
import java.util.concurrent.atomic.AtomicInteger;

/**
 * Limita taxa de requisições por IP nos endpoints públicos de autenticação (login e registro)
 * usando cache em memória com tamanho limitado.
 */
@ApplicationScoped
public class AuthRateLimiter {

    @ConfigProperty(name = "app.auth.rate-limit.enabled", defaultValue = "true")
    boolean enabled;

    @ConfigProperty(name = "app.auth.rate-limit.login-per-minute", defaultValue = "15")
    int loginLimit;

    @ConfigProperty(name = "app.auth.rate-limit.register-per-minute", defaultValue = "5")
    int registerLimit;

    private final Cache<String, AtomicInteger> loginBuckets = Caffeine.newBuilder()
            .maximumSize(10_000)
            .expireAfterWrite(Duration.ofMinutes(1))
            .build();

    private final Cache<String, AtomicInteger> registerBuckets = Caffeine.newBuilder()
            .maximumSize(10_000)
            .expireAfterWrite(Duration.ofMinutes(1))
            .build();

    public void verificarLogin(RoutingContext context) {
        verificar("login", extractClientIp(context), loginBuckets, loginLimit);
    }

    public void verificarRegistro(RoutingContext context) {
        verificar("register", extractClientIp(context), registerBuckets, registerLimit);
    }

    void verificarChave(String bucketTipo, String clientKey) {
        if ("register".equals(bucketTipo)) {
            verificar(bucketTipo, clientKey, registerBuckets, registerLimit);
        } else {
            verificar(bucketTipo, clientKey, loginBuckets, loginLimit);
        }
    }

    private void verificar(String acao, String clientKey, Cache<String, AtomicInteger> cache, int limite) {
        if (!enabled) {
            return;
        }
        AtomicInteger contador = cache.get(acao + ":" + clientKey, k -> new AtomicInteger(0));
        if (contador != null && contador.incrementAndGet() > limite) {
            throw new MuitasRequisicoesException("Muitas tentativas em sequência. Aguarde um minuto e tente novamente.");
        }
    }

    private String extractClientIp(RoutingContext context) {
        if (context == null || context.request() == null) {
            return "unknown";
        }
        String forwarded = context.request().getHeader("X-Forwarded-For");
        if (forwarded != null && !forwarded.isBlank()) {
            int comma = forwarded.indexOf(',');
            return (comma > 0 ? forwarded.substring(0, comma) : forwarded).trim();
        }
        return context.request().remoteAddress() != null
                ? context.request().remoteAddress().hostAddress()
                : "unknown";
    }
}
