using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Application.Services;

public class DashboardService : IDashboardService
{
    private const int QuantidadeUltimasTransacoes = 8;

    private readonly IContaService _contaService;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;

    public DashboardService(IContaService contaService, IRepositoryBase<Transacao> transacaoRepository)
    {
        _contaService = contaService;
        _transacaoRepository = transacaoRepository;
    }

    public DashboardResumoDTO MontarResumo(AuthData auth)
    {
        var contas = _contaService.ListarComSaldos(auth);

        var ultimas = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .Include(x => x.Conta)
            .Include(x => x.Categoria)
            .OrderByDescending(x => x.Datatransacao)
            .ThenByDescending(x => x.Id)
            .Take(QuantidadeUltimasTransacoes)
            .AsEnumerable()
            .Select(TransacaoResponseDTO.De)
            .ToList();

        return new DashboardResumoDTO(
            contas.Sum(c => c.SaldoAtual),
            contas.Sum(c => c.TotalReceitas),
            contas.Sum(c => c.TotalDespesas),
            contas,
            ultimas);
    }
}
