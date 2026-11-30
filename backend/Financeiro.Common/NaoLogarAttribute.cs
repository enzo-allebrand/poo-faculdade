namespace Financeiro.Common;

// Propriedade ou parâmetro de action com dado sensível que não pode ir para os logs
// (parâmetros gravados no log de erros). Senha, token e afins já são mascarados pelo nome.
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public class NaoLogarAttribute : Attribute
{
}
