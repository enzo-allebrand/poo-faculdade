namespace Financeiro.Domain.Entities;

// Usuário do sistema (tabela "usuario"). Cada usuário enxerga só as próprias contas, categorias e transações.
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SenhaHash { get; set; } = string.Empty;
}
