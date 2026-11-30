using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Financeiro.Api.Auth;
using Financeiro.Api.Configuracao;
using Financeiro.Api.Erros;
using Financeiro.Domain.DTO;
using Financeiro.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Financeiro.Api;

public class Startup
{
    // Política de rate limit do login e do cadastro (anti força-bruta).
    public const string PoliticaLogin = "login";

    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _env;

    public Startup(IConfiguration configuration, IWebHostEnvironment env)
    {
        _configuration = configuration;
        _env = env;
    }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ConexaoBanco.Montar(_configuration)));

        // LogErroActionFilter: parâmetros da action para o log de erros + tratamento da exceção (ErroApi).
        services.AddControllers(options => options.Filters.Add<LogErroActionFilter>())
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = RespostaValidacao);
        services.AddTransient<ErroApi>();

        // Atrás do Nginx (rota /api), o IP real do cliente vem em X-Forwarded-For (rate limit e log). O cabeçalho só
        // é aceito quando a conexão vem de um proxy confiável (ProxiesConfiaveis.Configurar): quem acessa a API direto
        // não consegue trocar o próprio IP para escapar do rate limit do login.
        services.Configure<ForwardedHeadersOptions>(options => ProxiesConfiaveis.Configurar(options, _configuration));

        ConfigureAuthorization(services);
        ConfigureRateLimiting(services);
        ConfigureCors(services);

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

        Persistence.DependencyInjectionConfig.Inject(services);
        Infrastructure.DependencyInjectionConfig.Inject(services, _configuration);
        Application.DependencyInjectionConfig.Inject(services);
    }

    public void Configure(IApplicationBuilder app)
    {
        app.UseForwardedHeaders();

        // Exceção fora das actions cai no ErrorController.
        app.UseExceptionHandler("/error");

        if (!_env.IsDevelopment())
        {
            app.UseHsts();
        }

        // Cabeçalhos de segurança em todas as respostas (a API só devolve JSON).
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            await next();
        });

        app.UseRouting();
        // CORS antes do rate limiter: garante os cabeçalhos Access-Control-* também nas respostas 429.
        app.UseCors("WebClient");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
            endpoints.MapHealthChecks("/health").AllowAnonymous();
        });
    }

    private void ConfigureAuthorization(IServiceCollection services)
    {
        var secao = _configuration.GetSection(JwtIssuerOptions.SecaoConfiguracao);
        var secret = secao["Secret"]
                     ?? throw new InvalidOperationException("Configuração 'Jwt:Secret' não definida (variável de ambiente Jwt__Secret).");

        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("A chave 'Jwt:Secret' deve possuir pelo menos 32 bytes.");
        }

        // Repositório público: valores de exemplo (SUBSTITUA..., troque...) são conhecidos e permitiriam forjar tokens.
        if (!_env.IsDevelopment() && (secret.Contains("SUBSTITUA", StringComparison.OrdinalIgnoreCase)
                                      || secret.Contains("troque", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Configure uma chave real em 'Jwt:Secret' (variável de ambiente Jwt__Secret) antes de executar em produção.");
        }

        var jwtOptions = new JwtIssuerOptions
        {
            Issuer = secao["Issuer"] ?? "financeiro-api",
            Audience = secao["Audience"] ?? "financeiro-web",
            ValidFor = TimeSpan.FromMinutes(int.TryParse(secao["ExpirationMinutes"], out var minutos) && minutos > 0 ? minutos : 1440),
            CookieSecure = bool.TryParse(secao["CookieSecure"], out var seguro) ? seguro : null,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
        };

        services.Configure<JwtIssuerOptions>(options =>
        {
            options.Issuer = jwtOptions.Issuer;
            options.Audience = jwtOptions.Audience;
            options.ValidFor = jwtOptions.ValidFor;
            options.CookieSecure = jwtOptions.CookieSecure;
            options.SigningCredentials = jwtOptions.SigningCredentials;
        });

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwtOptions.ParametrosValidacao();
                options.Events = new JwtBearerEvents
                {
                    // O token vem do cookie HttpOnly, não do header Authorization.
                    OnMessageReceived = context =>
                    {
                        context.Token = context.Request.Cookies[JwtIssuerOptions.NomeCookie];
                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await EscreverErro(context.Response, StatusCodes.Status401Unauthorized, "Usuário não autenticado.");
                    }
                };
            });

        // Endpoint sem atributo exige usuário autenticado (anônimo só com [AllowAnonymous]).
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    private static void ConfigureRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, cancellationToken) => new ValueTask(EscreverErro(
                context.HttpContext.Response,
                StatusCodes.Status429TooManyRequests,
                "Muitas tentativas em sequência. Aguarde um instante e tente novamente.",
                cancellationToken));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(httpContext), _ => JanelaPorMinuto(300)));

            options.AddPolicy(PoliticaLogin, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter($"{PoliticaLogin}:{Ip(httpContext)}", _ => JanelaPorMinuto(10)));
        });
    }

    // Origens do front (Angular) com credenciais (cookie). "Cors:AllowedOrigins"; em dev, o ng serve.
    private void ConfigureCors(IServiceCollection services)
    {
        var allowedOrigins = _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (allowedOrigins.Length == 0 && _env.IsDevelopment())
        {
            allowedOrigins = ["http://localhost:4200", "http://127.0.0.1:4200"];
        }

        services.AddCors(options =>
        {
            options.AddPolicy("WebClient", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy
                        .WithOrigins(allowedOrigins)
                        .AllowCredentials()
                        .WithHeaders("Accept", "Authorization", "Content-Type", "X-Requested-With")
                        .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS");
                }
            });
        });
    }

    // Erro de validação: 400 com { message, violations: [{ field, message }] } (o front lê os dois).
    private static IActionResult RespostaValidacao(ActionContext context)
    {
        var violacoes = context.ModelState
            .Where(x => x.Value is { Errors.Count: > 0 })
            .SelectMany(x => x.Value!.Errors.Select(e => new CampoInvalido(
                x.Key,
                e.Exception is not null || string.IsNullOrWhiteSpace(e.ErrorMessage) || e.ErrorMessage.Contains("JSON", StringComparison.OrdinalIgnoreCase)
                    ? "Dados da requisição em formato inválido."
                    : e.ErrorMessage)))
            .ToList();

        var mensagem = string.Join(" ", violacoes.Select(v => v.Message).Distinct());
        return new BadRequestObjectResult(new RetornoErro(string.IsNullOrWhiteSpace(mensagem) ? "Dados inválidos." : mensagem)
        {
            Violations = violacoes
        });
    }

    private static string Ip(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    private static FixedWindowRateLimiterOptions JanelaPorMinuto(int limite)
        => new() { PermitLimit = limite, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 };

    private static Task EscreverErro(HttpResponse response, int statusCode, string mensagem, CancellationToken cancellationToken = default)
    {
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        return response.WriteAsync(JsonSerializer.Serialize(new RetornoErro(mensagem)), cancellationToken);
    }
}
