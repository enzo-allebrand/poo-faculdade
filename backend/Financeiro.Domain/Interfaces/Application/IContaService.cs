using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;

namespace Financeiro.Domain.Interfaces.Application;

public interface IContaService
{
    IReadOnlyList<ContaSaldoDTO> ListarComSaldos(AuthData auth);
    ContaSaldoDTO Criar(AuthData auth, ContaRequest request);
    ContaSaldoDTO Atualizar(AuthData auth, int contaId, ContaRequest request);
    void Excluir(AuthData auth, int contaId);
}
