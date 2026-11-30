using System.ComponentModel.DataAnnotations;

namespace Financeiro.Domain.DTO.Auth;

public class RegisterRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Nome é obrigatório")]
    [StringLength(120, ErrorMessage = "Nome deve ter no máximo 120 caracteres")]
    public string Nome { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false, ErrorMessage = "E-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "E-mail inválido")]
    [StringLength(180, ErrorMessage = "E-mail deve ter no máximo 180 caracteres")]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false, ErrorMessage = "Senha é obrigatória")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Senha deve ter entre 6 e 100 caracteres")]
    public string Senha { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "E-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "E-mail inválido")]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false, ErrorMessage = "Senha é obrigatória")]
    public string Senha { get; set; } = string.Empty;
}

public record UserResponse(int Id, string Nome, string Email);

// Resultado do login/cadastro: a controller emite o token (cookie) a partir do Auth.
public record AuthResultado(AuthData Auth, UserResponse User);
