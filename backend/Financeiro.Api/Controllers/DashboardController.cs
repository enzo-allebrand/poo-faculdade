using Financeiro.Domain.DTO;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Controllers;

[Route("Dashboard")]
[Authorize]
public class DashboardController : FinanceiroControllerBase
{
    private readonly IDashboardService _service;

    public DashboardController(IDashboardService service)
    {
        _service = service;
    }

    [HttpGet]
    public ActionResult<DashboardResumoDTO> Resumo()
        => Ok(_service.MontarResumo(ObterAuth()));
}
