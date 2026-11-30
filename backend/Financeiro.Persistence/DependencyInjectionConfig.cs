using Financeiro.Domain.Interfaces.Repositories;
using Financeiro.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Persistence;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddScoped(typeof(IRepositoryBase<>), typeof(RepositoryBase<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
    }
}
