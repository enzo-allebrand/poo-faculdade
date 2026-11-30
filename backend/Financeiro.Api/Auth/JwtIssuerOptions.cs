using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Exceptions;
using Microsoft.IdentityModel.Tokens;

namespace Financeiro.Api.Auth;

// Emissão e leitura do JWT de sessão, que viaja no cookie HttpOnly "access_token" (o JavaScript do front
// não consegue ler o token). Configuração na seção "Jwt" (Jwt__Secret, Jwt__Issuer, Jwt__Audience,
// Jwt__ExpirationMinutes). Claim "sub" = id do usuário; sem e-mail/nome no token.
public class JwtIssuerOptions
{
    public const string SecaoConfiguracao = "Jwt";
    public const string NomeCookie = "access_token";

    public string Issuer { get; set; } = "financeiro-api";
    public string Audience { get; set; } = "financeiro-web";
    public TimeSpan ValidFor { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromMinutes(1);
    // null = automático: Secure quando a requisição chegou por HTTPS (inclusive via proxy com X-Forwarded-Proto).
    public bool? CookieSecure { get; set; }
    public SigningCredentials SigningCredentials { get; set; } = null!;

    public TokenValidationParameters ParametrosValidacao()
        => new()
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,
            ValidateAudience = true,
            ValidAudience = Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningCredentials.Key,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ClockSkew = ClockSkew,
            // Só HMAC-SHA256: bloqueia "alg:none" e troca de algoritmo.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };

    public string Token(AuthData auth)
    {
        var agora = DateTime.UtcNow;

        var jwt = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, auth.ToTokenSubject()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, new DateTimeOffset(agora).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
            ],
            notBefore: agora,
            expires: agora.Add(ValidFor),
            signingCredentials: SigningCredentials);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    // Valida o token de fato (assinatura, algoritmo, issuer, audience, validade). Sem token válido: 401.
    public AuthData GetAuthData(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new NaoAutenticadoException("Usuário não autenticado.");
        }

        try
        {
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var principal = handler.ValidateToken(token, ParametrosValidacao(), out _);
            return GetAuthData(principal);
        }
        catch (NaoAutenticadoException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new NaoAutenticadoException("Sessão inválida ou expirada.");
        }
    }

    // Principal já validado pelo middleware JwtBearer (MapInboundClaims = false).
    public static AuthData GetAuthData(ClaimsPrincipal principal)
        => AuthData.Parse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);

    // Cookie HttpOnly + SameSite=Lax (o navegador não envia em POST vindo de outro site: proteção contra CSRF).
    public CookieOptions OpcoesCookie(TimeSpan duracao, bool requisicaoHttps)
        => new()
        {
            HttpOnly = true,
            Secure = CookieSecure ?? requisicaoHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = duracao,
            Expires = duracao <= TimeSpan.Zero ? DateTimeOffset.UnixEpoch : DateTimeOffset.UtcNow.Add(duracao)
        };
}
