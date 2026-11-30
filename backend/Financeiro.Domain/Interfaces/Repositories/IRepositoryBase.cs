using System.Linq.Expressions;

namespace Financeiro.Domain.Interfaces.Repositories;

// Repositório genérico. Query devolve IQueryable AsNoTracking (pode encadear Include/Where/OrderBy/Select).
// FindById devolve a entidade rastreada (para alterar) ou null. Insert/Update/Remove gravam na hora.
public interface IRepositoryBase<TEntity> where TEntity : class
{
    IQueryable<TEntity> Query(Expression<Func<TEntity, bool>> where);
    TEntity? FindById(int id);
    void Insert(TEntity entity);
    void InsertRange(IEnumerable<TEntity> entities);
    void Update(TEntity entity);
    void Remove(TEntity entity);
    void RemoveRange(IEnumerable<TEntity> entities);
}
