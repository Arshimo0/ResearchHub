using Microsoft.Extensions.Options;
using ResearchHub.Infrastructure.Auth;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class PasswordHasherTests
{
    private static PasswordHasher Create(int iterations) =>
        new(Options.Create(new PasswordHashingSettings { Iterations = iterations }));

    [Fact]
    public void AHashVerifiesTheRightPassword_AndNoOtherPassword()
    {
        var hasher = Create(1000);
        var hash = hasher.Hash("SecurePass123!");

        Assert.True(hasher.Verify("SecurePass123!", hash));
        Assert.False(hasher.Verify("securepass123!", hash));
    }

    [Fact]
    public void TheHashRecordsItsIterationCount_AndEachHashGetsItsOwnSalt()
    {
        var hasher = Create(1234);

        var first = hasher.Hash("SecurePass123!");
        var second = hasher.Hash("SecurePass123!");

        Assert.EndsWith(".1234", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void AHashMadeWithAnotherIterationCountStillVerifies()
    {
        var old = Create(1000).Hash("SecurePass123!");

        Assert.True(Create(5000).Verify("SecurePass123!", old));
    }

    [Fact]
    public void OnlyAHashWithFewerIterationsThanTheCurrentSettingNeedsRehashing()
    {
        var current = Create(5000);

        Assert.True(current.NeedsRehash(Create(1000).Hash("x")));
        Assert.False(current.NeedsRehash(Create(5000).Hash("x")));
        Assert.False(current.NeedsRehash(Create(9000).Hash("x")));
        Assert.False(current.NeedsRehash("not-a-hash"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("a.b.c")]
    [InlineData("!!!.!!!.1000")]
    [InlineData("..1000")]
    public void AMalformedStoredHashIsAWrongPassword_NotAnErrorAndNeverAMatch(string stored)
    {
        Assert.False(Create(1000).Verify("SecurePass123!", stored));
    }

    [Fact]
    public void TheDefaultIs600000Iterations()
    {
        Assert.Equal(600_000, new PasswordHashingSettings().Iterations);
    }
}