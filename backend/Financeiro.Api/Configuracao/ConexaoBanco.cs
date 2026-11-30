using Npgsql;

namespace Financeiro.Api.Configuracao;

// Connection string do PostgreSQL: ConnectionStrings:DefaultConnection (ConnectionStrings__DefaultConnection)
// ou, se ausente, as variáveis da versão Java (DB_URL jdbc:postgresql://host:porta/banco?parametros, DB_USERNAME,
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

        return DeJdbc(jdbc, configuration["DB_USERNAME"], configuration["DB_PASSWORD"]);
    }

    // Converte a URL JDBC mantendo os parâmetros (sslmode, currentSchema...). Parâmetro desconhecido interrompe a
    // subida com erro claro, em vez de ser descartado em silêncio (ex.: perder um sslmode=require).
    public static string DeJdbc(string jdbc, string? usuario, string? senha)
    {
        var uri = new Uri(jdbc.Trim().Replace("jdbc:", string.Empty, StringComparison.OrdinalIgnoreCase));

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/')),
            Username = usuario,
            Password = senha
        };

        foreach (var par in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var partes = par.Split('=', 2);
            var nome = Uri.UnescapeDataString(partes[0]).Trim();
            var valor = partes.Length > 1 ? Uri.UnescapeDataString(partes[1]).Trim() : string.Empty;

            switch (nome.ToLowerInvariant())
            {
                case "sslmode":
                    builder.SslMode = valor.ToLowerInvariant() switch
                    {
                        "disable" => SslMode.Disable,
                        "allow" => SslMode.Allow,
                        "prefer" => SslMode.Prefer,
                        "require" => SslMode.Require,
                        "verify-ca" => SslMode.VerifyCA,
                        "verify-full" => SslMode.VerifyFull,
                        _ => throw new InvalidOperationException($"DB_URL: sslmode '{valor}' não reconhecido.")
                    };
                    break;
                case "currentschema":
                    builder.SearchPath = valor;
                    break;
                case "applicationname":
                    builder.ApplicationName = valor;
                    break;
                case "connecttimeout":
                    builder.Timeout = int.Parse(valor);
                    break;
                case "user":
                    builder.Username ??= valor;
                    break;
                case "password":
                    builder.Password ??= valor;
                    break;
                default:
                    throw new InvalidOperationException(
                        $"DB_URL: parâmetro '{nome}' não suportado. Use ConnectionStrings__DefaultConnection com a connection string do Npgsql.");
            }
        }

        return builder.ConnectionString;
    }
}
