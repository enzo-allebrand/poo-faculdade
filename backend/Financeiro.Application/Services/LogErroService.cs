using System.Reflection;
using System.Security.Cryptography;
using Financeiro.Common;
using Financeiro.Domain.DTO;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.Logging;

namespace Financeiro.Application.Services;

// Erro inesperado vai para o ILogger (saída do container) com um código de 8 caracteres, devolvido ao
// usuário para achar o erro no log. Parâmetros passam pelo JsonLog (senha/token mascarados).
public class LogErroService : ILogErroService
{
    private const string CaracteresCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly ILogger<LogErroService> _logger;

    public LogErroService(ILogger<LogErroService> logger)
    {
        _logger = logger;
    }

    public string Registrar(Exception ex, ContextoErro contexto)
    {
        var codigo = RandomNumberGenerator.GetString(CaracteresCodigo, 8);

        try
        {
            _logger.LogError(ex,
                "Erro {CodigoErro} em {Metodo} {Rota} (usuário {UsuarioId}, IP {Ip}). Parâmetros: {Parametros}",
                codigo, contexto.Metodo, contexto.Rota, contexto.UsuarioId, contexto.Ip, JsonLog.Serializar(contexto.Parametros));
        }
        catch (Exception)
        {
            // O registro do erro nunca pode mudar a resposta.
        }

        return codigo;
    }

    public static Exception Desembrulhar(Exception ex)
    {
        while (ex is AggregateException or TargetInvocationException && ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        return ex;
    }

    public static bool EhErroDeDominio(Exception ex)
        => Desembrulhar(ex) is RegraNegocioException or NaoAutenticadoException or RecursoNaoEncontradoException or ConflitoException;
}
