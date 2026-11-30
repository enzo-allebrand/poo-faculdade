using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Financeiro.Api.Configuracao;

// De quem a API aceita X-Forwarded-For/X-Forwarded-Proto. "ForwardedHeaders:ProxiesConfiaveis" (IPs ou redes CIDR,
// ex.: ForwardedHeaders__ProxiesConfiaveis__0=172.18.0.0/16). Sem configuração: loopback e redes privadas (onde ficam
// o Nginx e os containers do Docker). Uma conexão vinda da internet direto na porta da API não é confiável, então o
// cabeçalho é ignorado e o rate limit usa o IP real da conexão.
public static class ProxiesConfiaveis
{
    private static readonly string[] RedesPadrao =
    [
        "127.0.0.0/8",
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "::1/128",
        "fc00::/7"
    ];

    public static void Configurar(ForwardedHeadersOptions options, IConfiguration configuration)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // Só o IP acrescentado pelo proxy imediatamente à frente da API.
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        var configurados = configuration.GetSection("ForwardedHeaders:ProxiesConfiaveis").Get<string[]>() ?? [];
        var entradas = configurados.Length > 0 ? configurados : RedesPadrao;

        foreach (var entrada in entradas.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()))
        {
            if (entrada.Contains('/'))
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(entrada));
            }
            else
            {
                options.KnownProxies.Add(IPAddress.Parse(entrada));
            }
        }
    }
}
