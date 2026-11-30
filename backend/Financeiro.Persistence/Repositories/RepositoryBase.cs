using System.Linq.Expressions;
using Financeiro.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Persistence.Repositories;

public class RepositoryBase<TEntity> : IRepositoryBase<TEntity> where TEntity : class
{
    private readonly AppDbContext _context;
    private readonly DbSet<TEntity> _dbSet;

    public RepositoryBase(AppDbContext context)
    {
        _context = context;
        _dbSet = context.Set<TEntity>();
    }

    public IQueryable<TEntity> Query(Expression<Func<TEntity, bool>> where)
        => _dbSet.Where(where).AsNoTracking();

    public TEntity? FindById(int id)
        => _dbSet.Find(id);

    public void Insert(TEntity entity)
    {
        _dbSet.Add(entity);
        _context.SaveChanges();
    }

    public void InsertRange(IEnumerable<TEntity> entities)
    {
        _dbSet.AddRange(entities);
        _context.SaveChanges();
    }

    public void Update(TEntity entity)
    {
        _dbSet.Update(entity);
        _context.SaveChanges();
    }

    public void Remove(TEntity entity)
    {
        _dbSet.Remove(entity);
        _context.SaveChanges();
    }

    public void RemoveRange(IEnumerable<TEntity> entities)
    {
        _dbSet.RemoveRange(entities);
        _context.SaveChanges();
    }
}
