using Financeiro.Domain.DTO;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Controllers;

[Route("Categoria")]
[Authorize]
public class CategoriaController : FinanceiroControllerBase
{
    private readonly ICategoriaService _service;

    public CategoriaController(ICategoriaService service)
    {
        _service = service;
    }

    [HttpGet("findAll")]
    public ActionResult<IReadOnlyList<CategoriaDTO>> FindAll()
        => Ok(_service.Listar(ObterAuth()));

    [HttpPost]
    public ActionResult<CategoriaDTO> Create([FromBody] CategoriaRequest request)
        => StatusCode(StatusCodes.Status201Created, _service.Criar(ObterAuth(), request));

    [HttpPut("{id:int}")]
    public ActionResult<CategoriaDTO> Update(int id, [FromBody] CategoriaRequest request)
        => Ok(_service.Atualizar(ObterAuth(), id, request));

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        _service.Excluir(ObterAuth(), id);
        return NoContent();
    }
}
