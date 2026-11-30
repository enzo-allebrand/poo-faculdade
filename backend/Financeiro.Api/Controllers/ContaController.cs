using Financeiro.Domain.DTO;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Controllers;

[Route("Conta")]
[Authorize]
public class ContaController : FinanceiroControllerBase
{
    private readonly IContaService _service;
    private readonly IDashboardService _dashboardService;

    public ContaController(IContaService service, IDashboardService dashboardService)
    {
        _service = service;
        _dashboardService = dashboardService;
    }

    [HttpGet("findAll")]
    public ActionResult<IReadOnlyList<ContaSaldoDTO>> FindAll()
        => Ok(_service.ListarComSaldos(ObterAuth()));

    [HttpGet("saldos")]
    public ActionResult<DashboardResumoDTO> Saldos()
        => Ok(_dashboardService.MontarResumo(ObterAuth()));

    [HttpPost]
    public ActionResult<ContaSaldoDTO> Create([FromBody] ContaRequest request)
        => StatusCode(StatusCodes.Status201Created, _service.Criar(ObterAuth(), request));

    [HttpPut("{id:int}")]
    public ActionResult<ContaSaldoDTO> Update(int id, [FromBody] ContaRequest request)
        => Ok(_service.Atualizar(ObterAuth(), id, request));

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        _service.Excluir(ObterAuth(), id);
        return NoContent();
    }
}
