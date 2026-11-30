using Npgsql;

namespace Financeiro.Api.Configuracao;

// Connection string do PostgreSQL: ConnectionStrings:DefaultConnection (ConnectionStrings__DefaultConnection)
// ou, se ausente, as variáveis da versão Java (DB_URL jdbc:postgresql://host:porta/banco, DB_USERNAME,
// DB_PASSWORD), para o compose do servidor continuar funcionando sem mudança.
public static class ConexaoBanco
{
    public static string Montar(IConfiguration configuration)
    {
        var direta = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(direta))
        {
            return direta;
        }

        var jdbc = configuration["DB_URL"];
        if (string.IsNullOrWhiteSpace(jdbc))
        {
            throw new InvalidOperationException("Configure ConnectionStrings__DefaultConnection (ou DB_URL/DB_USERNAME/DB_PASSWORD).");
        }

        var uri = new Uri(jdbc.Replace("jdbc:", string.Empty, StringComparison.OrdinalIgnoreCase));
        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.Trim('/'),
            Username = configuration["DB_USERNAME"],
            Password = configuration["DB_PASSWORD"]
        }.ConnectionString;
    }
}
