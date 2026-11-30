using Financeiro.Infrastructure.Security;

namespace Financeiro.Tests.Security;

// Usuários cadastrados pela versão Java/Quarkus têm hash "$2a$10$...": precisam continuar entrando.
public class BcryptPasswordHasherTests
{
    private readonly BcryptPasswordHasher _hasher = new();

    [Fact]
    public void VerificaHash2aCusto10NoFormatoJava()
    {
        var hash = BCrypt.Net.BCrypt.HashPassword("senha123", 10);
        var hashJava = "$2a$" + hash[4..];

        Assert.StartsWith("$2a$10$", hashJava);
        Assert.Equal(60, hashJava.Length);
        Assert.True(_hasher.Verificar("senha123", hashJava));
        Assert.False(_hasher.Verificar("senha124", hashJava));
    }

    [Fact]
    public void VerificaVetorDeTesteConhecido2a()
    {
        // Vetor de teste clássico do BCrypt (OpenBSD/jBCrypt): senha "U*U".
        const string hash = "$2a$05$CCCCCCCCCCCCCCCCCCCCC.E5YPO9kmyuRGyh0XouQYb4YMJKvyOeW";

        Assert.True(_hasher.Verificar("U*U", hash));
        Assert.False(_hasher.Verificar("U*V", hash));
    }

    [Fact]
    public void HashGeradoUsaCusto10EVerifica()
    {
        var hash = _hasher.Hash("senha123");

        Assert.Matches(@"^\$2[aby]\$10\$", hash);
        Assert.True(_hasher.Verificar("senha123", hash));
        Assert.False(_hasher.Verificar("errada", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("texto-qualquer")]
    public void HashInvalidoNaoAutentica(string hash)
    {
        Assert.False(_hasher.Verificar("senha123", hash));
    }

    // Bug conhecido: BcryptPasswordHasher.Verificar só captura SaltParseException; um hash truncado no banco
    // lança ArgumentOutOfRangeException (login responderia 500 em vez de 401). Reativar após a correção.
    [Fact]
    public void HashTruncadoNaoAutentica()
    {
        Assert.False(_hasher.Verificar("senha123", "$2a$10$curto"));
    }
}
