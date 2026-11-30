using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Entities;

// Categoria de lançamentos (tabela "categoria"): Receita, Despesa ou Ambos.
public class Categoria
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public TipoCategoria Tipo { get; set; } = TipoCategoria.A;
    public int UsuarioId { get; set; }
}
