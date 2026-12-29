using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using ResearchHub.Application.Auth;
using Xunit;

namespace ResearchHub.IntegrationTests;

/// <summary>The same app as the other tests, with small limits so they can be reached.</summary>
public class RateLimitedWebApplicationFactory : CustomWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:WindowSeconds"] = "60",
                ["RateLimiting:CredentialsPermitLimit"] = "3",
                ["RateLimiting:LookupPermitLimit"] = "2",
                ["RateLimiting:GlobalPermitLimit"] = "12",
            }));
    }
}

// Each class gets its own app instance, so the counters of one never leak into another.

public class CredentialRateLimitTests : IClassFixture<RateLimitedWebApplicationFactory>
{
    private readonly HttpClient _client;

    public CredentialRateLimitTests(RateLimitedWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private Task<HttpResponseMessage> SendLoginAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("nobody@example.com", "WrongPass123!")),
        };
        request.Headers.Add("Origin", "http://localhost:5173");
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task LoginAndRegisterShareOneBudget_AndTheRejectionExplainsItself()
    {
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendLoginAsync()).StatusCode);

        var limited = await SendLoginAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);

        var retryAfter = int.Parse(limited.Headers.GetValues("Retry-After").Single());
        Assert.InRange(retryAfter, 1, 60);

        var body = await limited.Content.ReadAsStringAsync();
        Assert.Contains("Too Many Requests", body);
        Assert.Contains("traceId", body);
        Assert.Contains($"Try again in {retryAfter} seconds", body);

        // The browser can only read the 429 if it carries the CORS header.
        Assert.Equal("http://localhost:5173", limited.Headers.GetValues("Access-Control-Allow-Origin").Single());

        var register = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("limited@example.com", "Limited", "SecurePass123!"));
        Assert.Equal(HttpStatusCode.TooManyRequests, register.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/health")).StatusCode);
    }
}

public class LookupRateLimitTests : IClassFixture<RateLimitedWebApplicationFactory>
{
    private readonly HttpClient _client;

    public LookupRateLimitTests(RateLimitedWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResult> RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Looker", "SecurePass123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<AuthResult>())!;
    }

    private void Authenticate(AuthResult auth) =>
        _client.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);

    private Task<HttpResponseMessage> LookupAsync(string email) =>
        _client.GetAsync($"/api/users/lookup?email={Uri.EscapeDataString(email)}");

    [Fact]
    public async Task Lookup_IsLimitedPerUser_NotPerAddress()
    {
        var first = await RegisterAsync("rl-lookup1@example.com");
        var second = await RegisterAsync("rl-lookup2@example.com");

        Authenticate(first);
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync("nobody1@example.com")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync("nobody2@example.com")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LookupAsync("nobody3@example.com")).StatusCode);

        // The second user has a budget of their own, from the same address.
        Authenticate(second);
        Assert.Equal(HttpStatusCode.NotFound, (await LookupAsync("nobody1@example.com")).StatusCode);
    }
}

public class GlobalRateLimitTests : IClassFixture<RateLimitedWebApplicationFactory>
{
    private readonly HttpClient _client;

    public GlobalRateLimitTests(RateLimitedWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task EveryEndpoint_IsLimitedPerClient()
    {
        for (var i = 0; i < 12; i++)
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/health")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await _client.GetAsync("/api/health")).StatusCode);
    }
}