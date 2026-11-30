using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Financeiro.Tests.Integracao;

// Porte do FinanceiroApiTest (Quarkus) para a API .NET: mesmo contrato HTTP que o front Angular usa.
// Cada instância da classe (uma por teste) sobe a API com um banco em memória próprio.
public class FinanceiroApiTests : IDisposable
{
    private const string NomeCookie = "access_token";

    private readonly FinanceiroApiFactory _factory = new();
    private readonly HttpClient _client;

    public FinanceiroApiTests()
    {
        // Cookie controlado manualmente (como o .cookie("access_token", ...) do RestAssured).
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData("/Dashboard")]
    [InlineData("/Conta/findAll")]
    [InlineData("/Categoria/findAll")]
    [InlineData("/Transacao/findAll")]
    [InlineData("/auth/me")]
    public async Task EndpointsProtegidosExigemAutenticacao(string rota)
    {
        var resposta = await _client.GetAsync(rota);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        await AssertCorpoErro(resposta);
    }

    [Fact]
    public async Task FluxoCompletoComJwtHttpOnlyEFilaDeEventos()
    {
        // 1. Registro com cookie HttpOnly
        var regRes = await Post("/auth/register", new { nome = "Enzo Teste", email = "enzo@setrem.edu.br", senha = "senha123" });
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var regBody = await Json(regRes);
        Assert.Equal("Enzo Teste", regBody.GetProperty("nome").GetString());
        Assert.Equal("enzo@setrem.edu.br", regBody.GetProperty("email").GetString());

        var setCookieRegistro = SetCookieAccessToken(regRes);
        Assert.NotNull(setCookieRegistro);
        Assert.Contains("HttpOnly", setCookieRegistro, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookieRegistro, StringComparison.OrdinalIgnoreCase);
        // Jwt:CookieSecure não configurado: Secure segue o esquema da requisição (aqui http, então sem Secure).
        Assert.DoesNotContain("secure", setCookieRegistro, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrEmpty(ValorCookie(regRes)));

        // E-mail duplicado retorna 409
        var dupRes = await Post("/auth/register", new { nome = "Outro", email = "enzo@setrem.edu.br", senha = "senha123" });
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);
        await AssertCorpoErro(dupRes);

        // Login inválido retorna 401
        var loginErrado = await Post("/auth/login", new { email = "enzo@setrem.edu.br", senha = "errada" });
        Assert.Equal(HttpStatusCode.Unauthorized, loginErrado.StatusCode);
        await AssertCorpoErro(loginErrado);

        // Login válido
        var loginRes = await Post("/auth/login", new { email = "enzo@setrem.edu.br", senha = "senha123" });
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var authCookie = ValorCookie(loginRes);
        Assert.False(string.IsNullOrEmpty(authCookie));

        var meRes = await Get("/auth/me", authCookie);
        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);
        Assert.Equal("Enzo Teste", (await Json(meRes)).GetProperty("nome").GetString());

        // 2. Criar duas contas
        var conta1Res = await Post("/Conta", new { descricao = "Nubank", saldoInicial = 1000 }, authCookie);
        Assert.Equal(HttpStatusCode.Created, conta1Res.StatusCode);
        var conta1Id = (await Json(conta1Res)).GetProperty("id").GetInt32();

        var conta2Res = await Post("/Conta", new { descricao = "Carteira", saldoInicial = 200 }, authCookie);
        Assert.Equal(HttpStatusCode.Created, conta2Res.StatusCode);
        var conta2Id = (await Json(conta2Res)).GetProperty("id").GetInt32();

        // 3. Criar categoria personalizada e verificar categorias padrão
        var catRes = await Post("/Categoria", new { descricao = "Mercado", tipo = "D" }, authCookie);
        Assert.Equal(HttpStatusCode.Created, catRes.StatusCode);
        var catId = (await Json(catRes)).GetProperty("id").GetInt32();

        var categoriasRes = await Get("/Categoria/findAll", authCookie);
        Assert.Equal(HttpStatusCode.OK, categoriasRes.StatusCode);
        var categorias = (await Json(categoriasRes)).EnumerateArray().ToList();
        Assert.True(categorias.Count >= 7);
        var catSalarioId = categorias.First(c => c.GetProperty("descricao").GetString() == "Salário").GetProperty("id").GetInt32();

        // 4. Lançar transações assíncronas (202 Accepted)
        var lanc1 = await Post("/Transacao", new
        {
            descricao = "Salário Mensal",
            valor = 3000,
            tipo = "R",
            contaId = conta1Id,
            categoriaId = catSalarioId
        }, authCookie);
        Assert.Equal(HttpStatusCode.Accepted, lanc1.StatusCode);
        Assert.Equal("ENFILEIRADO", (await Json(lanc1)).GetProperty("status").GetString());

        var lanc2 = await Post("/Transacao", new
        {
            descricao = "Supermercado",
            valor = 150,
            tipo = "D",
            contaId = conta2Id,
            categoriaId = catId
        }, authCookie);
        Assert.Equal(HttpStatusCode.Accepted, lanc2.StatusCode);
        Assert.Equal("ENFILEIRADO", (await Json(lanc2)).GetProperty("status").GetString());

        // Ainda não gravado: a gravação só acontece quando o "consumidor" processa a fila.
        Assert.Empty((await Json(await Get("/Transacao/findAll", authCookie))).EnumerateArray());
        await DrenarFilaEAguardar(authCookie, 2);

        // 5. Filtrar transações por conta e categoria
        var filtroRes = await Get($"/Transacao/findAll?contaId={conta2Id}&categoriaId={catId}", authCookie);
        Assert.Equal(HttpStatusCode.OK, filtroRes.StatusCode);
        var filtradas = (await Json(filtroRes)).EnumerateArray().ToList();
        Assert.Single(filtradas);
        Assert.Equal("Supermercado", filtradas[0].GetProperty("descricao").GetString());

        // Integridade referencial ao tentar excluir conta/categoria em uso
        var delConta = await Delete($"/Conta/{conta1Id}", authCookie);
        Assert.Equal(HttpStatusCode.Conflict, delConta.StatusCode);
        await AssertCorpoErro(delConta);
        var delCategoria = await Delete($"/Categoria/{catId}", authCookie);
        Assert.Equal(HttpStatusCode.Conflict, delCategoria.StatusCode);
        await AssertCorpoErro(delCategoria);

        // 6. Transferência assíncrona (202 Accepted)
        var transfRes = await Post("/Transacao/transferencia", new
        {
            contaOrigemId = conta1Id,
            contaDestinoId = conta2Id,
            valor = 500,
            descricao = "Saque para carteira"
        }, authCookie);
        Assert.Equal(HttpStatusCode.Accepted, transfRes.StatusCode);
        Assert.Equal("ENFILEIRADO", (await Json(transfRes)).GetProperty("status").GetString());

        await DrenarFilaEAguardar(authCookie, 4);

        // 7. Validar Dashboard (Nubank = 3500, Carteira = 550, Geral = 4050)
        var dash = await Json(await GetOk("/Dashboard", authCookie));
        Assert.Equal(4050m, dash.GetProperty("saldoGeral").GetDecimal());
        Assert.Equal(3500m, SaldoDaConta(dash, "Nubank"));
        Assert.Equal(550m, SaldoDaConta(dash, "Carteira"));

        // 8. Isolamento entre usuários
        var outroRes = await Post("/auth/register", new { nome = "Outro Usuário", email = "outro@setrem.edu.br", senha = "senha123" });
        Assert.Equal(HttpStatusCode.Created, outroRes.StatusCode);
        var outroCookie = ValorCookie(outroRes);

        var contasOutro = await Json(await GetOk("/Conta/findAll", outroCookie));
        Assert.Equal(0, contasOutro.GetArrayLength());

        // 9. Excluir uma perna da transferência remove as duas pernas
        var saidas = await Json(await GetOk($"/Transacao/findAll?contaId={conta1Id}&tipo=D", authCookie));
        var transfSaidaId = saidas[0].GetProperty("id").GetInt32();

        var delTransf = await Delete($"/Transacao/{transfSaidaId}", authCookie);
        Assert.Equal(HttpStatusCode.NoContent, delTransf.StatusCode);

        var dashDepois = await Json(await GetOk("/Dashboard", authCookie));
        Assert.Equal(4000m, SaldoDaConta(dashDepois, "Nubank"));
        Assert.Equal(50m, SaldoDaConta(dashDepois, "Carteira"));

        // 10. Logout
        var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        logoutReq.Headers.Add("Cookie", $"{NomeCookie}={authCookie}");
        var logoutRes = await _client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.NoContent, logoutRes.StatusCode);

        var setCookieLogout = SetCookieAccessToken(logoutRes);
        Assert.NotNull(setCookieLogout);
        Assert.True(
            setCookieLogout.Contains("max-age=0", StringComparison.OrdinalIgnoreCase)
            || setCookieLogout.Contains("1970", StringComparison.Ordinal),
            $"Set-Cookie do logout não expira o cookie: {setCookieLogout}");
    }

    [Fact]
    public async Task ValidacaoRetorna400ComMessage()
    {
        var resposta = await Post("/auth/register", new { nome = "Fulano", email = "nao-e-email", senha = "123" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var corpo = await AssertCorpoErro(resposta);
        Assert.Contains("E-mail inválido", corpo.GetProperty("message").GetString());
        Assert.Contains("Senha deve ter entre 6 e 100 caracteres", corpo.GetProperty("message").GetString());
        Assert.Null(SetCookieAccessToken(resposta));
    }

    [Fact]
    public async Task JsonMalformadoRetorna400ComMessage()
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
        {
            Content = new StringContent("{ isto não é json", System.Text.Encoding.UTF8, "application/json")
        };
        var resposta = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        await AssertCorpoErro(resposta);
    }

    [Theory]
    [InlineData("lixo")]
    [InlineData("eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiIxIiwiaXNzIjoiZmluYW5jZWlyby1hcGkiLCJhdWQiOiJmaW5hbmNlaXJvLXdlYiIsImV4cCI6NDEwMjQ0NDgwMH0.")]
    public async Task CookieForjadoOuDesconhecidoRetorna401(string token)
    {
        var resposta = await Get("/auth/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        await AssertCorpoErro(resposta);
    }

    [Fact]
    public async Task TokenAssinadoComOutraChaveRetorna401()
    {
        var opcoes = new Financeiro.Api.Auth.JwtIssuerOptions
        {
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes("outra-chave-qualquer-com-mais-de-32-bytes-xyz")),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)
        };
        var token = opcoes.Token(new Financeiro.Domain.DTO.Auth.AuthData(1));

        var resposta = await Get("/Conta/findAll", token);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        await AssertCorpoErro(resposta);
    }

    [Fact]
    public async Task RecursoDeOutroUsuarioRetorna404ComMessage()
    {
        var donoCookie = ValorCookie(await Post("/auth/register", new { nome = "Dono", email = "dono@teste.com", senha = "senha123" }));
        var contaId = (await Json(await Post("/Conta", new { descricao = "Privada", saldoInicial = 10 }, donoCookie))).GetProperty("id").GetInt32();

        var intrusoCookie = ValorCookie(await Post("/auth/register", new { nome = "Intruso", email = "intruso@teste.com", senha = "senha123" }));
        var resposta = await Delete($"/Conta/{contaId}", intrusoCookie);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        await AssertCorpoErro(resposta);
    }

    [Fact]
    public async Task HealthCheckResponde200SemAutenticacao()
    {
        var resposta = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task DrenarFilaEAguardar(string cookie, int quantidadeEsperada)
    {
        _factory.DrenarFila();

        var lista = await Json(await GetOk("/Transacao/findAll", cookie));
        Assert.Equal(quantidadeEsperada, lista.GetArrayLength());
    }

    private static decimal SaldoDaConta(JsonElement dashboard, string descricao)
        => dashboard.GetProperty("contas").EnumerateArray()
            .First(c => c.GetProperty("descricao").GetString() == descricao)
            .GetProperty("saldoAtual").GetDecimal();

    private Task<HttpResponseMessage> Post(string rota, object corpo, string? cookie = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(corpo) };
        ComCookie(req, cookie);
        return _client.SendAsync(req);
    }

    private Task<HttpResponseMessage> Get(string rota, string? cookie)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, rota);
        ComCookie(req, cookie);
        return _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> GetOk(string rota, string cookie)
    {
        var resposta = await Get(rota, cookie);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return resposta;
    }

    private Task<HttpResponseMessage> Delete(string rota, string cookie)
    {
        var req = new HttpRequestMessage(HttpMethod.Delete, rota);
        ComCookie(req, cookie);
        return _client.SendAsync(req);
    }

    private static void ComCookie(HttpRequestMessage req, string? cookie)
    {
        if (cookie is not null)
        {
            req.Headers.Add("Cookie", $"{NomeCookie}={cookie}");
        }
    }

    private static async Task<JsonElement> Json(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        return JsonDocument.Parse(texto).RootElement.Clone();
    }

    // Erros sempre no formato { "message": "..." } (campos extras opcionais: codigoErro, violations).
    private static async Task<JsonElement> AssertCorpoErro(HttpResponseMessage resposta)
    {
        Assert.StartsWith("application/json", resposta.Content.Headers.ContentType?.MediaType);
        var corpo = await Json(resposta);
        Assert.Equal(JsonValueKind.Object, corpo.ValueKind);
        Assert.True(corpo.TryGetProperty("message", out var mensagem), "Corpo de erro sem 'message'.");
        Assert.False(string.IsNullOrWhiteSpace(mensagem.GetString()));
        foreach (var propriedade in corpo.EnumerateObject())
        {
            Assert.Contains(propriedade.Name, new[] { "message", "codigoErro", "violations" });
        }

        return corpo;
    }

    private static string? SetCookieAccessToken(HttpResponseMessage resposta)
        => resposta.Headers.TryGetValues("Set-Cookie", out var valores)
            ? valores.FirstOrDefault(v => v.StartsWith($"{NomeCookie}=", StringComparison.Ordinal))
            : null;

    private static string ValorCookie(HttpResponseMessage resposta)
    {
        var setCookie = SetCookieAccessToken(resposta) ?? throw new InvalidOperationException("Resposta sem Set-Cookie access_token.");
        var par = setCookie.Split(';', 2)[0];
        return par[(NomeCookie.Length + 1)..];
    }
}
