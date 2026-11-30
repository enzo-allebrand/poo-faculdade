using System.Reflection;
using Financeiro.Api;
using Financeiro.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Financeiro.Tests.Security;

// Toda action exige [Authorize] (na classe ou na action), exceto exatamente as anônimas listadas.
public class ControllersSecurityTests
{
    private static readonly HashSet<string> AnonimasPermitidas =
    [
        "AuthController.Register",
        "AuthController.Login",
        "AuthController.Logout",
        "ErrorController.Handle"
    ];

    public static IEnumerable<object[]> Actions()
        => ListarActions().Select(a => new object[] { Nome(a) });

    private static IEnumerable<MethodInfo> ListarActions()
        => typeof(Startup).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => !m.IsSpecialName
                            && m.DeclaringType != typeof(ControllerBase)
                            && m.DeclaringType != typeof(object)
                            && m.DeclaringType != typeof(FinanceiroControllerBase)
                            && !m.IsDefined(typeof(NonActionAttribute), true)));

    private static string Nome(MethodInfo m) => $"{m.ReflectedType!.Name}.{m.Name}";

    private static MethodInfo Action(string nome)
        => ListarActions().Single(m => Nome(m) == nome);

    private static bool Tem<TAtributo>(MethodInfo m) where TAtributo : Attribute
        => m.IsDefined(typeof(TAtributo), true) || m.ReflectedType!.IsDefined(typeof(TAtributo), true);

    [Fact]
    public void EncontraAsControllers()
    {
        var controllers = ListarActions().Select(m => m.ReflectedType!.Name).Distinct().ToList();

        Assert.Contains("AuthController", controllers);
        Assert.Contains("ContaController", controllers);
        Assert.Contains("CategoriaController", controllers);
        Assert.Contains("TransacaoController", controllers);
        Assert.Contains("DashboardController", controllers);
        Assert.Contains("ErrorController", controllers);
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void ActionEstaProtegidaOuEAnonimaPermitida(string nome)
    {
        var action = Action(nome);

        if (AnonimasPermitidas.Contains(nome))
        {
            Assert.True(Tem<AllowAnonymousAttribute>(action), $"{nome} deveria ser [AllowAnonymous].");
            return;
        }

        Assert.True(Tem<AuthorizeAttribute>(action), $"{nome} não tem [Authorize] (classe ou action).");
        Assert.False(Tem<AllowAnonymousAttribute>(action), $"{nome} não pode ser [AllowAnonymous].");
    }

    [Fact]
    public void ConjuntoDeActionsAnonimasEExatamente()
    {
        var anonimas = ListarActions().Where(Tem<AllowAnonymousAttribute>).Select(Nome).ToHashSet();

        Assert.Equal(AnonimasPermitidas.OrderBy(x => x), anonimas.OrderBy(x => x));
    }

    [Theory]
    [InlineData("AuthController.Register")]
    [InlineData("AuthController.Login")]
    public void CadastroELoginTemRateLimitDeLogin(string nome)
    {
        var atributo = Action(nome).GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(atributo);
        Assert.Equal(Startup.PoliticaLogin, atributo.PolicyName);
    }
}
