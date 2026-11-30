using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;

namespace Financeiro.Domain.Interfaces.Application;

public interface ICategoriaService
{
    IReadOnlyList<CategoriaDTO> Listar(AuthData auth);
    CategoriaDTO Criar(AuthData auth, CategoriaRequest request);
    CategoriaDTO Atualizar(AuthData auth, int categoriaId, CategoriaRequest request);
    void Excluir(AuthData auth, int categoriaId);
}
