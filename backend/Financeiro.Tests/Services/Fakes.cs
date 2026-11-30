using System.Linq.Expressions;
using Financeiro.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Financeiro.Tests.Services;

// Repositórios e unidade de trabalho substitutos (NSubstitute) apoiados em listas em memória.
// Include(...) do EF é no-op sobre IQueryable de LINQ-to-objects: popular Conta/Categoria nos dados fake.
public static class Fakes
{
    public static IRepositoryBase<T> Repositorio<T>(List<T> lista) where T : class
    {
        var repo = Substitute.For<IRepositoryBase<T>>();
        var propriedadeId = typeof(T).GetProperty("Id") ?? throw new InvalidOperationException($"{typeof(T).Name} sem Id.");

        int LerId(T entidade) => (int)propriedadeId.GetValue(entidade)!;

        void Adicionar(T entidade)
        {
            if (LerId(entidade) == 0)
            {
                propriedadeId.SetValue(entidade, lista.Count == 0 ? 1 : lista.Max(LerId) + 1);
            }

            lista.Add(entidade);
        }

        repo.Query(Arg.Any<Expression<Func<T, bool>>>())
            .Returns(c => lista.AsQueryable().Where(c.Arg<Expression<Func<T, bool>>>()));
        repo.FindById(Arg.Any<int>()).Returns(c => lista.FirstOrDefault(x => LerId(x) == c.Arg<int>()));
        repo.When(x => x.Insert(Arg.Any<T>())).Do(c => Adicionar(c.Arg<T>()));
        repo.When(x => x.InsertRange(Arg.Any<IEnumerable<T>>())).Do(c =>
        {
            foreach (var entidade in c.Arg<IEnumerable<T>>().ToList())
            {
                Adicionar(entidade);
            }
        });
        repo.When(x => x.Remove(Arg.Any<T>())).Do(c => lista.Remove(c.Arg<T>()));
        repo.When(x => x.RemoveRange(Arg.Any<IEnumerable<T>>())).Do(c =>
        {
            foreach (var entidade in c.Arg<IEnumerable<T>>().ToList())
            {
                lista.Remove(entidade);
            }
        });

        return repo;
    }

    // ExecuteInTransaction executa o delegate; EmTransacao indica se a chamada está dentro dele.
    public static UnitOfWorkFake UnitOfWork() => new();
}

public class UnitOfWorkFake
{
    public IUnitOfWork Substituto { get; } = Substitute.For<IUnitOfWork>();
    public bool EmTransacao { get; private set; }
    public int Transacoes { get; private set; }

    public UnitOfWorkFake()
    {
        Substituto.When(x => x.ExecuteInTransaction(Arg.Any<Action>())).Do(c => Executar(() =>
        {
            c.Arg<Action>()();
            return true;
        }));
    }

    // Registra o overload genérico para o tipo de retorno usado pelo serviço.
    public UnitOfWorkFake Para<T>()
    {
        Substituto.ExecuteInTransaction(Arg.Any<Func<T>>()).Returns(c => Executar(c.Arg<Func<T>>()));
        return this;
    }

    private T Executar<T>(Func<T> acao)
    {
        Transacoes++;
        EmTransacao = true;
        try
        {
            return acao();
        }
        finally
        {
            EmTransacao = false;
        }
    }
}
