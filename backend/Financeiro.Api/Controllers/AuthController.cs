using Financeiro.Api.Auth;
using Financeiro.Common;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Financeiro.Api.Controllers;

// Cadastro, login (cookie HttpOnly com o JWT), logout (apaga o cookie) e usuário atual.
[Route("auth")]
public class AuthController : FinanceiroControllerBase
{
    private readonly IAuthService _service;

    public AuthController(IAuthService service)
    {
        _service = service;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public ActionResult<UserResponse> Register([FromBody, NaoLogar] RegisterRequest request)
    {
        var resultado = _service.Registrar(request);
        GravarCookie(resultado.Auth);
        return StatusCode(StatusCodes.Status201Created, resultado.User);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(Startup.PoliticaLogin)]
    public ActionResult<UserResponse> Login([FromBody, NaoLogar] LoginRequest request)
    {
        var resultado = _service.Autenticar(request);
        GravarCookie(resultado.Auth);
        return Ok(resultado.User);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public IActionResult Logout()
    {
        Response.Cookies.Append(JwtIssuerOptions.NomeCookie, string.Empty, JwtOptions.OpcoesCookie(TimeSpan.Zero, Request.IsHttps));
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserResponse> Me()
        => Ok(_service.ObterUsuarioAtual(ObterAuth()));

    private void GravarCookie(AuthData auth)
        => Response.Cookies.Append(JwtIssuerOptions.NomeCookie, JwtOptions.Token(auth), JwtOptions.OpcoesCookie(JwtOptions.ValidFor, Request.IsHttps));
}
