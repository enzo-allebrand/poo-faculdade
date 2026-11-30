using Microsoft.Extensions.Configuration;

namespace Financeiro.Infrastructure.Messaging;

// Seção "Kafka" do appsettings / variáveis Kafka__*. Aceita também KAFKA_BOOTSTRAP_SERVERS (nome usado
// na versão Java), para o compose do servidor continuar funcionando.
public class KafkaOptions
{
    public const string Secao = "Kafka";

    public bool Habilitado { get; set; } = true;
    public string BootstrapServers { get; set; } = string.Empty;
    public string Topico { get; set; } = "financeiro-transacoes";
    public string GrupoConsumidor { get; set; } = "financeiro-worker";

    public const string BootstrapPadrao = "localhost:9092";

    // Ordem: Kafka:BootstrapServers -> KAFKA_BOOTSTRAP_SERVERS -> localhost:9092 (valor vazio não conta).
    public static KafkaOptions Ler(IConfiguration configuration)
    {
        var opcoes = new KafkaOptions();
        configuration.GetSection(Secao).Bind(opcoes);

        if (string.IsNullOrWhiteSpace(opcoes.BootstrapServers))
        {
            var legado = configuration["KAFKA_BOOTSTRAP_SERVERS"];
            opcoes.BootstrapServers = string.IsNullOrWhiteSpace(legado) ? BootstrapPadrao : legado.Trim();
        }

        return opcoes;
    }
}
