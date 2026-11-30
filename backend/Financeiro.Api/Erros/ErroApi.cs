using Financeiro.Application.Services;
using Financeiro.Domain.DTO;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Financeiro.Api.Erros;

// Ponto único de resposta a erro (LogErroActionFilter, ErrorController). Corpo sempre { "message": ... }:
//  - RegraNegocioException 400, NaoAutenticadoException 401, RecursoNaoEncontradoException 404,
//    ConflitoException 409 — mensagem original, sem log.
//  - índice único/FK violados (corrida entre requisições): 409 com mensagem genérica de conflito.
//  - demais: 500, mensagem genérica + código registrado no log (em Development, a mensagem real).
public class ErroApi
{
    public const string MensagemGenerica = "Ocorreu um erro inesperado ao processar a solicitação.";
    public const string MensagemConflito = "Já existe um registro conflitante ou há registros vinculados. Atualize e tente novamente.";
    public const string MensagemRequisicaoInvalida = "Requisição inválida.";

    private readonly ILogErroService _logErroService;
    private readonly IWebHostEnvironment _env;

    public ErroApi(ILogErroService logErroService, IWebHostEnvironment env)
    {
        _logErroService = logErroService;
        _env = env;
    }

    public ObjectResult Tratar(Exception ex, HttpContext httpContext)
    {
        var erro = LogErroService.Desembrulhar(ex);

        var (status, retorno) = erro switch
        {
            RegraNegocioException => (StatusCodes.Status400BadRequest, new RetornoErro(erro.Message)),
            NaoAutenticadoException => (StatusCodes.Status401Unauthorized, new RetornoErro(erro.Message)),
            RecursoNaoEncontradoException => (StatusCodes.Status404NotFound, new RetornoErro(erro.Message)),
            ConflitoException => (StatusCodes.Status409Conflict, new RetornoErro(erro.Message)),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, new RetornoErro(MensagemRequisicaoInvalida)),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } }
                => (StatusCodes.Status409Conflict, new RetornoErro(MensagemConflito)),
            _ => (StatusCodes.Status500InternalServerError, ErroReal(ex, erro, httpContext))
        };

        return new ObjectResult(retorno) { StatusCode = status };
    }

    public string RegistrarMiddleware(Exception ex, HttpContext httpContext, string? rotaOriginal)
    {
        var contexto = MontarContexto(httpContext);
        contexto.Rota = rotaOriginal ?? contexto.Rota;
        return _logErroService.Registrar(ex, contexto);
    }

    public ContextoErro MontarContexto(HttpContext httpContext)
    {
        var parametros = httpContext.Items[LogErroActionFilter.ChaveParametros] as IDictionary<string, object?>
                         ?? httpContext.Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString());

        return new ContextoErro
        {
            UsuarioId = LerUsuarioId(httpContext),
            Ip = httpContext.Connection.RemoteIpAddress?.ToString(),
            Metodo = httpContext.Request.Method,
            Rota = httpContext.Request.Path.Value,
            Parametros = parametros
        };
    }

    private RetornoErro ErroReal(Exception ex, Exception erro, HttpContext httpContext)
        => new(_env.IsDevelopment() ? erro.Message : MensagemGenerica)
        {
            CodigoErro = _logErroService.Registrar(ex, MontarContexto(httpContext))
        };

    // Usuário já validado pelo middleware JwtBearer (sem validar o token de novo). Anônimo: null.
    private static int? LerUsuarioId(HttpContext httpContext)
    {
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        try
        {
            return JwtIssuerOptions.GetAuthData(httpContext.User).IdUsuario;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
