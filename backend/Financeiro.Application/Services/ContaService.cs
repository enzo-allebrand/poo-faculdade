using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;

namespace Financeiro.Application.Services;

public class ContaService : IContaService
{
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;

    public ContaService(IRepositoryBase<Conta> contaRepository, IRepositoryBase<Transacao> transacaoRepository)
    {
        _contaRepository = contaRepository;
        _transacaoRepository = transacaoRepository;
    }

    // Saldo atual = saldo inicial + receitas - despesas de cada conta.
    public IReadOnlyList<ContaSaldoDTO> ListarComSaldos(AuthData auth)
    {
        var contas = _contaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .OrderBy(x => x.Id)
            .ToList();

        var totais = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .GroupBy(x => new { x.ContaId, x.Tipo })
            .Select(g => new { g.Key.ContaId, g.Key.Tipo, Total = g.Sum(x => x.Valor) })
            .ToList();

        return contas.Select(conta =>
        {
            var receitas = totais.Where(t => t.ContaId == conta.Id && t.Tipo == TipoTransacao.R).Sum(t => t.Total);
            var despesas = totais.Where(t => t.ContaId == conta.Id && t.Tipo == TipoTransacao.D).Sum(t => t.Total);
            return new ContaSaldoDTO(conta.Id, conta.Descricao, conta.SaldoInicial, receitas, despesas, conta.SaldoInicial + receitas - despesas);
        }).ToList();
    }

    public ContaSaldoDTO Criar(AuthData auth, ContaRequest request)
    {
        var conta = new Conta
        {
            Descricao = request.Descricao.Trim(),
            SaldoInicial = request.SaldoInicial ?? 0m,
            UsuarioId = auth.IdUsuario
        };

        _contaRepository.Insert(conta);
        return new ContaSaldoDTO(conta.Id, conta.Descricao, conta.SaldoInicial, 0m, 0m, conta.SaldoInicial);
    }

    public ContaSaldoDTO Atualizar(AuthData auth, int contaId, ContaRequest request)
    {
        var conta = BuscarDoUsuario(auth, contaId);

        conta.Descricao = request.Descricao.Trim();
        if (request.SaldoInicial is not null)
        {
            conta.SaldoInicial = request.SaldoInicial.Value;
        }

        _contaRepository.Update(conta);
        return ListarComSaldos(auth).First(c => c.Id == contaId);
    }

    public void Excluir(AuthData auth, int contaId)
    {
        var conta = BuscarDoUsuario(auth, contaId);

        if (_transacaoRepository.Query(x => x.ContaId == contaId && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new ConflitoException("Não é possível excluir uma conta que possui transações vinculadas.");
        }

        _contaRepository.Remove(conta);
    }

    // Conta de outro usuário responde "não encontrada" (não revela que o id existe).
    private Conta BuscarDoUsuario(AuthData auth, int contaId)
    {
        var conta = _contaRepository.FindById(contaId);
        if (conta is null || conta.UsuarioId != auth.IdUsuario)
        {
            throw new RecursoNaoEncontradoException("Conta não encontrada.");
        }

        return conta;
    }
}
