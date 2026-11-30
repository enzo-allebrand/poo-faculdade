namespace Financeiro.Domain.Enums;

// Conversão dos códigos recebidos da API ("R", "D", "A") para os enums.
public static class CodigosTipo
{
    // Vazio/nulo = Ambos (A). Qualquer coisa além de R, D ou A (inclusive números, "R,D") = null.
    public static TipoCategoria? Categoria(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return TipoCategoria.A;
        }

        return codigo.Trim().ToUpperInvariant() switch
        {
            "R" => TipoCategoria.R,
            "D" => TipoCategoria.D,
            "A" => TipoCategoria.A,
            _ => null
        };
    }

    // Só R ou D; vazio ou qualquer outro valor = null.
    public static TipoTransacao? Transacao(string? codigo)
        => codigo?.Trim().ToUpperInvariant() switch
        {
            "R" => TipoTransacao.R,
            "D" => TipoTransacao.D,
            _ => null
        };
}
