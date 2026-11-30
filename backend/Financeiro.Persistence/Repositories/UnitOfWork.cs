using Financeiro.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Persistence.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public void ExecuteInTransaction(Action action)
        => ExecuteInTransaction(() =>
        {
            action();
            return true;
        });

    public T ExecuteInTransaction<T>(Func<T> action)
    {
        // Transação já aberta (chamada aninhada) ou provedor em memória dos testes: executa direto.
        if (_context.Database.CurrentTransaction is not null || !_context.Database.IsRelational())
        {
            return action();
        }

        using var transaction = _context.Database.BeginTransaction();
        try
        {
            var resultado = action();
            transaction.Commit();
            return resultado;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
