using Microsoft.Extensions.Configuration;

namespace Financeiro.Infrastructure.Messaging;

// Seção "Kafka" do appsettings / variáveis Kafka__*. Aceita também KAFKA_BOOTSTRAP_SERVERS (nome usado
// na versão Java), para o compose do servidor continuar funcionando.
public class KafkaOptions
{
    public const string Secao = "Kafka";

    public bool Habilitado { get; set; } = true;
    public string BootstrapServers { get; set; } = "localhost:9092";
    public string Topico { get; set; } = "financeiro-transacoes";
    public string GrupoConsumidor { get; set; } = "financeiro-worker";

    public static KafkaOptions Ler(IConfiguration configuration)
    {
        var opcoes = new KafkaOptions();
        configuration.GetSection(Secao).Bind(opcoes);

        var legado = configuration["KAFKA_BOOTSTRAP_SERVERS"];
        if (string.IsNullOrWhiteSpace(configuration[$"{Secao}:BootstrapServers"]) && !string.IsNullOrWhiteSpace(legado))
        {
            opcoes.BootstrapServers = legado;
        }

        return opcoes;
    }
}
