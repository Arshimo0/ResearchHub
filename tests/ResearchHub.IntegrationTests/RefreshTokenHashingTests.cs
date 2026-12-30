using Microsoft.Extensions.Options;
using ResearchHub.Infrastructure.Auth;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class RefreshTokenHashingTests
{
    private static TokenService Create() => new(Options.Create(new JwtSettings
    {
        Secret = new string('x', 40),
        Issuer = "ResearchHub",
        Audience = "ResearchHubClient",
        AccessTokenExpiryMinutes = 30,
    }));

    [Fact]
    public void HashesWithSha256AsUppercaseHex()
    {
        // The migration computes the same value in SQL, so this known answer protects both.
        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", Create().HashRefreshToken("abc"));
    }

    [Fact]
    public void SameTokenAlwaysGivesTheSameHash_AndDifferentTokensDiffer()
    {
        var service = Create();

        Assert.Equal(service.HashRefreshToken("token-one"), service.HashRefreshToken("token-one"));
        Assert.NotEqual(service.HashRefreshToken("token-one"), service.HashRefreshToken("token-two"));
    }

    [Fact]
    public void AHashOfAGeneratedTokenIs64HexCharactersAndDoesNotContainTheToken()
    {
        var service = Create();
        var token = service.GenerateRefreshToken();

        var hash = service.HashRefreshToken(token);

        Assert.Matches("^[0-9A-F]{64}$", hash);
        Assert.DoesNotContain(token, hash);
    }
}