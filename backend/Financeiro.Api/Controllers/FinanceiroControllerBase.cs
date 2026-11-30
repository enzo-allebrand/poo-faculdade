using Financeiro.Api.Auth;
using Financeiro.Domain.DTO.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Financeiro.Api.Controllers;

// Base das controllers: a action só lê o usuário do token, chama o service e devolve o resultado; a regra
// de negócio fica no service e as exceções são tratadas pelo LogErroActionFilter (ErroApi).
[ApiController]
public abstract class FinanceiroControllerBase : ControllerBase
{
    // Usuário do token já validado pelo middleware (cookie HttpOnly).
    protected AuthData ObterAuth()
        => JwtIssuerOptions.GetAuthData(User);

    protected JwtIssuerOptions JwtOptions
        => HttpContext.RequestServices.GetRequiredService<IOptions<JwtIssuerOptions>>().Value;
}
