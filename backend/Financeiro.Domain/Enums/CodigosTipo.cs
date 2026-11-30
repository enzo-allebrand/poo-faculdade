namespace Financeiro.Domain.Enums;

// Conversão dos códigos recebidos da API ("R", "D", "A") para os enums.
public static class CodigosTipo
{
    // Vazio/nulo = Ambos (A). Código desconhecido = null.
    public static TipoCategoria? Categoria(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return TipoCategoria.A;
        }

        return Enum.TryParse<TipoCategoria>(codigo.Trim(), ignoreCase: true, out var tipo) && Enum.IsDefined(tipo) ? tipo : null;
    }

    // Código desconhecido ou vazio = null.
    public static TipoTransacao? Transacao(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return null;
        }

        return Enum.TryParse<TipoTransacao>(codigo.Trim(), ignoreCase: true, out var tipo) && Enum.IsDefined(tipo) ? tipo : null;
    }
}
