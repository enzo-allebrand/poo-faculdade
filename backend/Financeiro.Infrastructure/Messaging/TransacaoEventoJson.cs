using System.Text.Json;

namespace Financeiro.Infrastructure.Messaging;

// Formato JSON do evento no tópico: camelCase (o mesmo da versão Java).
public static class TransacaoEventoJson
{
    public static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);
}
