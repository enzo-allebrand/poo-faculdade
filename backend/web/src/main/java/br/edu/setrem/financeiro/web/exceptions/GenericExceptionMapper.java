package br.edu.setrem.financeiro.web.exceptions;

import br.edu.setrem.financeiro.implementation.models.ErrorResponse;
import io.quarkus.security.ForbiddenException;
import io.quarkus.security.UnauthorizedException;
import jakarta.ws.rs.WebApplicationException;
import jakarta.ws.rs.core.MediaType;
import jakarta.ws.rs.core.Response;
import jakarta.ws.rs.ext.ExceptionMapper;
import jakarta.ws.rs.ext.Provider;
import org.jboss.logging.Logger;

import java.util.UUID;

/**
 * Garante que exceções não tratadas retornem JSON limpo sem expor detalhes internos ao cliente.
 */
@Provider
public class GenericExceptionMapper implements ExceptionMapper<Throwable> {

    private static final Logger LOG = Logger.getLogger(GenericExceptionMapper.class);

    @Override
    public Response toResponse(Throwable exception) {
        if (exception instanceof UnauthorizedException) {
            return Response.status(Response.Status.UNAUTHORIZED)
                    .type(MediaType.APPLICATION_JSON)
                    .entity(new ErrorResponse("Autenticação obrigatória."))
                    .build();
        }
        if (exception instanceof ForbiddenException) {
            return Response.status(Response.Status.FORBIDDEN)
                    .type(MediaType.APPLICATION_JSON)
                    .entity(new ErrorResponse("Acesso negado."))
                    .build();
        }
        if (exception instanceof WebApplicationException wae) {
            int status = wae.getResponse() != null ? wae.getResponse().getStatus() : 500;
            if (status < 500) {
                String msg = switch (status) {
                    case 400 -> "Requisição inválida. Verifique os dados enviados.";
                    case 401 -> "Autenticação obrigatória.";
                    case 403 -> "Acesso negado.";
                    case 404 -> "Recurso não encontrado.";
                    case 405 -> "Método HTTP não permitido.";
                    case 415 -> "Formato de conteúdo não suportado.";
                    default -> "Não foi possível processar a requisição.";
                };
                return Response.status(status)
                        .type(MediaType.APPLICATION_JSON)
                        .entity(new ErrorResponse(msg))
                        .build();
            }
        }

        String errorId = UUID.randomUUID().toString();
        LOG.errorf(exception, "Erro interno não tratado [errorId=%s]", errorId);
        return Response.status(Response.Status.INTERNAL_SERVER_ERROR)
                .type(MediaType.APPLICATION_JSON)
                .entity(new ErrorResponse("Erro interno. Tente novamente."))
                .build();
    }
}
