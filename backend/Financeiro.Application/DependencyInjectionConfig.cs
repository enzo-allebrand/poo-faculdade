using Financeiro.Application.Services;
using Financeiro.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Application;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddTransient<IAuthService, AuthService>();
        services.AddTransient<ICategoriaService, CategoriaService>();
        services.AddTransient<IContaService, ContaService>();
        services.AddTransient<IDashboardService, DashboardService>();
        services.AddTransient<ITransacaoService, TransacaoService>();
        services.AddTransient<ILogErroService, LogErroService>();
    }
}
