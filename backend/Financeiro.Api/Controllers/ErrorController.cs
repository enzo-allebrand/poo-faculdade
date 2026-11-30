using Financeiro.Api.Erros;
using Financeiro.Domain.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Controllers;

// UseExceptionHandler("/error"): exceções fora das actions (middleware, leitura do corpo).
[ApiController]
[AllowAnonymous]
[Route("error")]
[ApiExplorerSettings(IgnoreApi = true)]
public class ErrorController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly ErroApi _erroApi;

    public ErrorController(IWebHostEnvironment env, ErroApi erroApi)
    {
        _env = env;
        _erroApi = erroApi;
    }

    [HttpGet]
    [HttpPost]
    [HttpPut]
    [HttpDelete]
    public IActionResult Handle()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();

        if (feature?.Error is BadHttpRequestException)
        {
            return BadRequest(new RetornoErro(ErroApi.MensagemRequisicaoInvalida));
        }

        var codigo = feature?.Error is not null ? _erroApi.RegistrarMiddleware(feature.Error, HttpContext, feature.Path) : null;
        var mensagem = _env.IsDevelopment() && feature?.Error is not null ? feature.Error.Message : ErroApi.MensagemGenerica;

        return StatusCode(StatusCodes.Status500InternalServerError, new RetornoErro(mensagem) { CodigoErro = codigo });
    }
}
