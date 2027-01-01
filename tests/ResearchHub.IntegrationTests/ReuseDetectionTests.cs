using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using ResearchHub.Application.Auth;
using Xunit;

namespace ResearchHub.IntegrationTests;

/// <summary>The same app, with no grace period, so a replay is judged as reuse straight away.</summary>
public class ZeroGraceWebApplicationFactory : CustomWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RefreshTokens:ReuseGraceSeconds"] = "0",
            }));
    }
}

public class ReuseDetectionTests : IClassFixture<ZeroGraceWebApplicationFactory>
{
    private readonly HttpClient _client;

    public ReuseDetectionTests(ZeroGraceWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResult> RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Reuse Tester", "SecurePass123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<AuthResult>())!;
    }

    private async Task<AuthResult> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "SecurePass123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<AuthResult>())!;
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));

    private Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(refreshToken));

    [Fact]
    public async Task ReplayingAnAlreadyUsedToken_EndsEverySessionOfThatUser_IncludingTheNewestOne()
    {
        var phone = await RegisterAsync("reuse2@example.com");
        var laptop = await LoginAsync("reuse2@example.com");

        var rotated = await RefreshAsync(phone.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var successor = (await rotated.Content.ReadJsonAsync<AuthResult>())!;

        // The old token shows up again, so a copy of it exists somewhere.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken)).StatusCode);

        // Every session of that user is now dead, including the ones that did nothing wrong.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(successor.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task ReuseOnlyAffectsTheUserWhoseTokenWasReplayed()
    {
        var victim = await RegisterAsync("reuse3-victim@example.com");
        var bystander = await RegisterAsync("reuse3-bystander@example.com");

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(victim.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(victim.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(bystander.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task ReplayingATokenAfterLoggingOut_AlsoEndsTheUsersOtherSessions()
    {
        var phone = await RegisterAsync("reuse4@example.com");
        var laptop = await LoginAsync("reuse4@example.com");

        Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync(phone.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
    }
}