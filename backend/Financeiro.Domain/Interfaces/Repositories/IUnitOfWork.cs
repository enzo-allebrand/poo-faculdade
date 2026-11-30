namespace Financeiro.Domain.Interfaces.Repositories;

// Transação de banco envolvendo várias gravações (ex.: usuário + categorias padrão no cadastro).
public interface IUnitOfWork
{
    void ExecuteInTransaction(Action action);
    T ExecuteInTransaction<T>(Func<T> action);
}
