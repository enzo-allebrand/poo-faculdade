using Financeiro.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var host = CreateHostBuilder(args).Build();

        // Migrations no boot. A primeira (BaselineFinanceiro) só cria as tabelas que não existem: o banco
        // já criado pela versão Java é aproveitado sem perder dados.
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (context.Database.IsRelational())
            {
                context.Database.Migrate();
            }
        }

        host.Run();
    }

    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureWebHostDefaults(webBuilder =>
            {
                // Não expor o header "Server: Kestrel" (reduz fingerprinting).
                webBuilder.ConfigureKestrel(options => options.AddServerHeader = false);
                webBuilder.UseStartup<Startup>();
            });
}
