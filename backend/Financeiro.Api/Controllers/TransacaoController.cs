using Financeiro.Domain.DTO;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Controllers;

// Lançar e transferir respondem 202 (Accepted): o evento vai para o Kafka e é gravado em seguida.
[Route("Transacao")]
[Authorize]
public class TransacaoController : FinanceiroControllerBase
{
    private readonly ITransacaoService _service;

    public TransacaoController(ITransacaoService service)
    {
        _service = service;
    }

    [HttpGet("findAll")]
    public ActionResult<IReadOnlyList<TransacaoResponseDTO>> FindAll(
        [FromQuery] int? contaId,
        [FromQuery] int? categoriaId,
        [FromQuery] string? tipo,
        [FromQuery] string? dataInicio,
        [FromQuery] string? dataFim,
        [FromQuery] string? busca)
        => Ok(_service.ListarFiltradas(ObterAuth(), new TransacaoFiltro(contaId, categoriaId, tipo, dataInicio, dataFim, busca)));

    [HttpPost]
    public ActionResult<EventoEnfileiradoDTO> Create([FromBody] TransacaoRequest request)
        => Accepted(_service.SolicitarLancamento(ObterAuth(), request));

    [HttpPost("transferencia")]
    public ActionResult<EventoEnfileiradoDTO> Transferir([FromBody] TransferenciaDTO request)
        => Accepted(_service.SolicitarTransferencia(ObterAuth(), request));

    [HttpPut("{id:int}")]
    public ActionResult<TransacaoResponseDTO> Update(int id, [FromBody] TransacaoRequest request)
        => Ok(_service.Atualizar(ObterAuth(), id, request));

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id, [FromQuery] bool excluirPar = true)
    {
        _service.Excluir(ObterAuth(), id, excluirPar);
        return NoContent();
    }
}
