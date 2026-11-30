using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Financeiro.Api.Auth;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Tokens;

namespace Financeiro.Tests.Security;

public class JwtIssuerOptionsTests
{
    private const string Chave = "chave-de-teste-com-mais-de-32-bytes-0123456789abcdef";

    private static JwtIssuerOptions Opcoes(string chave = Chave, bool? cookieSecure = null)
        => new()
        {
            CookieSecure = cookieSecure,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)), SecurityAlgorithms.HmacSha256)
        };

    [Fact]
    public void TokenEmitidoEValidadoDevolveOMesmoUsuario()
    {
        var opcoes = Opcoes();

        var token = opcoes.Token(new AuthData(42));

        Assert.Equal(42, opcoes.GetAuthData(token).IdUsuario);
    }

    [Fact]
    public void SubEOIdDoUsuarioESemDadosPessoais()
    {
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(Opcoes().Token(new AuthData(42)));

        Assert.Equal("42", jwt.Subject);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal("financeiro-api", jwt.Issuer);
        Assert.Contains("financeiro-web", jwt.Audiences);
        Assert.DoesNotContain(jwt.Claims, c => c.Type is "email" or "name" or JwtRegisteredClaimNames.Email or JwtRegisteredClaimNames.Name);
    }

    [Fact]
    public void TokenAssinadoComOutraChaveERejeitado()
    {
        var token = Opcoes("outra-chave-qualquer-com-mais-de-32-bytes-xyz").Token(new AuthData(42));

        Assert.Throws<NaoAutenticadoException>(() => Opcoes().GetAuthData(token));
    }

    [Fact]
    public void TokenAdulteradoERejeitado()
    {
        var partes = Opcoes().Token(new AuthData(42)).Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(partes[1])).Replace("\"sub\":\"42\"", "\"sub\":\"1\"");
        Assert.Contains("\"sub\":\"1\"", payload);
        var adulterado = $"{partes[0]}.{Base64UrlEncoder.Encode(payload)}.{partes[2]}";

        Assert.Throws<NaoAutenticadoException>(() => Opcoes().GetAuthData(adulterado));
    }

    [Fact]
    public void TokenComAlgNoneERejeitado()
    {
        var exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var cabecalho = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var corpo = Base64UrlEncoder.Encode($"{{\"sub\":\"42\",\"iss\":\"financeiro-api\",\"aud\":\"financeiro-web\",\"exp\":{exp}}}");

        Assert.Throws<NaoAutenticadoException>(() => Opcoes().GetAuthData($"{cabecalho}.{corpo}."));
    }

    [Fact]
    public void TokenComOutroAlgoritmoHmacERejeitado()
    {
        var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave + Chave));
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "financeiro-api", "financeiro-web", [new Claim("sub", "42")], DateTime.UtcNow, DateTime.UtcNow.AddHours(1),
            new SigningCredentials(chave, SecurityAlgorithms.HmacSha512)));

        var opcoes = new JwtIssuerOptions { SigningCredentials = new SigningCredentials(chave, SecurityAlgorithms.HmacSha256) };

        Assert.Throws<NaoAutenticadoException>(() => opcoes.GetAuthData(token));
    }

    [Fact]
    public void TokenExpiradoERejeitado()
    {
        var opcoes = Opcoes();
        var agora = DateTime.UtcNow;
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            opcoes.Issuer, opcoes.Audience, [new Claim(JwtRegisteredClaimNames.Sub, "42")],
            notBefore: agora.AddHours(-2), expires: agora.AddMinutes(-5), signingCredentials: opcoes.SigningCredentials));

        Assert.Throws<NaoAutenticadoException>(() => opcoes.GetAuthData(token));
    }

    [Fact]
    public void TokenDeOutroIssuerOuAudienceERejeitado()
    {
        var token = Opcoes().Token(new AuthData(42));

        var outroIssuer = Opcoes();
        outroIssuer.Issuer = "outro";
        var outraAudience = Opcoes();
        outraAudience.Audience = "outra";

        Assert.Throws<NaoAutenticadoException>(() => outroIssuer.GetAuthData(token));
        Assert.Throws<NaoAutenticadoException>(() => outraAudience.GetAuthData(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nao.e.jwt")]
    public void TokenAusenteOuInvalidoERejeitado(string? token)
    {
        Assert.Throws<NaoAutenticadoException>(() => Opcoes().GetAuthData(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    public void SubInvalidoERejeitado(string? sub)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(sub is null ? [] : [new Claim(JwtRegisteredClaimNames.Sub, sub)]));

        Assert.Throws<NaoAutenticadoException>(() => JwtIssuerOptions.GetAuthData(principal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CookieEHttpOnlyLaxESecureSegueARequisicaoQuandoAutomatico(bool requisicaoHttps)
    {
        var cookie = Opcoes(cookieSecure: null).OpcoesCookie(TimeSpan.FromHours(1), requisicaoHttps);

        Assert.True(cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
        Assert.Equal("/", cookie.Path);
        Assert.Equal(TimeSpan.FromHours(1), cookie.MaxAge);
        Assert.Equal(requisicaoHttps, cookie.Secure);
        Assert.True(cookie.Expires > DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void CookieSecureConfiguradoPrevaleceSobreARequisicao(bool cookieSecure, bool requisicaoHttps)
    {
        var cookie = Opcoes(cookieSecure: cookieSecure).OpcoesCookie(TimeSpan.FromHours(1), requisicaoHttps);

        Assert.Equal(cookieSecure, cookie.Secure);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
    }

    [Fact]
    public void CookieDeLogoutExpiraNaHora()
    {
        var cookie = Opcoes().OpcoesCookie(TimeSpan.Zero, requisicaoHttps: false);

        Assert.Equal(TimeSpan.Zero, cookie.MaxAge);
        Assert.Equal(DateTimeOffset.UnixEpoch, cookie.Expires);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
    }
}
