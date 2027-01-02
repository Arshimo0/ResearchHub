using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Net;
using System.Net.Http.Json;
using ResearchHub.Application.Auth;
using Xunit;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResearchHub.Infrastructure.Persistence;
using Microsoft.Extensions.Options;
using ResearchHub.Domain.Entities;
using ResearchHub.Infrastructure.Auth;
namespace ResearchHub.IntegrationTests
{
    public class AuthEndpointsTests : IClassFixture<CustomWebApplicationFactory>
    {
        private readonly CustomWebApplicationFactory _factory;
        private readonly HttpClient _client;

        public AuthEndpointsTests(CustomWebApplicationFactory factory)
        {
            _factory = factory;
            _client = factory.CreateClient();
        }
        private async Task<AuthResult> RegisterAsync(string email)
        {
            var response = await _client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest(email, "Logout Tester", "SecurePass123!"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadJsonAsync<AuthResult>())!;
        }

        private async Task<AuthResult> LoginAsync(string email)
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "SecurePass123!"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadJsonAsync<AuthResult>())!;
        }

        private Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
            _client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(refreshToken));

        private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
            _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));

        [Fact]
        public async Task Register_WithWeakPassword_Returns400WithFieldErrors()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest("weak@example.com", "Weak User", "1234"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"password\"", body);
        }
        [Fact]
        public async Task Refresh_ReturnsNewTokenPair_AndRotationRejectsTheOldToken()
        {
            var register = await _client.PostAsJsonAsync("/api/auth/register",
                new RegisterRequest("refresh1@example.com", "Refresh User", "SecurePass123!"));
            Assert.Equal(HttpStatusCode.OK, register.StatusCode);
            var first = await register.Content.ReadJsonAsync<AuthResult>();

            var refreshed = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first!.RefreshToken));
            Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
            var second = await refreshed.Content.ReadJsonAsync<AuthResult>();

            Assert.NotEqual(first.RefreshToken, second!.RefreshToken);
            Assert.Equal(first.User.Id, second.User.Id);

            // Rotation: each refresh token is single-use
            var reuse = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
            Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        }

        [Fact]
        public async Task Refresh_WithUnknownToken_Returns401()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest("not-a-real-token"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
            [Fact]
        public async Task Logout_RevokesTheRefreshToken_SoItCanNoLongerRenewTheSession()
        {
            var session = await RegisterAsync("logout1@example.com");

            var logout = await LogoutAsync(session.RefreshToken);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

            var refresh = await RefreshAsync(session.RefreshToken);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        [Fact]
        public async Task Logout_AlwaysAnswersNoContent_SoItRevealsNothingAboutWhichTokensExist()
        {
            var session = await RegisterAsync("logout2@example.com");

            Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync("a-token-that-never-existed")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync(session.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync(session.RefreshToken)).StatusCode);
        }

        [Fact]
        public async Task Logout_EndsOnlyThatSession_NotTheUsersOtherSessions()
        {
            var phone = await RegisterAsync("logout3@example.com");
            var laptop = await LoginAsync("logout3@example.com");

            Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync(phone.RefreshToken)).StatusCode);

            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
        }
        [Fact]
        public async Task ValidationErrors_ReadNaturally_ForEveryFieldAtOnce()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("nope", "", "123"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("Enter a valid email address.", body);
            Assert.Contains("Display name is required.", body);
            Assert.Contains("Password must be at least 8 characters.", body);
            Assert.DoesNotContain("must not be empty", body);
            Assert.DoesNotContain("You entered", body);
        }
            [Fact]
        public async Task RefreshTokens_AreStoredHashed_NeverAsIssued()
        {
            var session = await RegisterAsync("hashed1@example.com");

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ResearchHubDbContext>();
            var stored = await db.RefreshTokens
                .Where(t => t.UserId == session.User.Id)
                .Select(t => t.TokenHash)
                .ToListAsync();

            var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session.RefreshToken)));
            Assert.Equal(new[] { expected }, stored);
            Assert.DoesNotContain(session.RefreshToken, stored);
        }
        
        [Fact]
        public async Task ReplayingATokenJustAfterItWasUsed_IsRejectedButKeepsTheOtherSessionsAlive()
        {
            var phone = await RegisterAsync("reuse1@example.com");
            var laptop = await LoginAsync("reuse1@example.com");

            var rotated = await RefreshAsync(phone.RefreshToken);
            Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
            var successor = (await rotated.Content.ReadJsonAsync<AuthResult>())!;

            // Two browser tabs racing look like this: the same token arrives a moment later.
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phone.RefreshToken)).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(successor.RefreshToken)).StatusCode);
        }
        private async Task AddUserWithWeakHashAsync(string email, string password)
        {
            var weak = new PasswordHasher(Options.Create(new PasswordHashingSettings { Iterations = 1000 }));

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ResearchHubDbContext>();
            db.Users.Add(new User(email, "Old Account", weak.Hash(password)));
            await db.SaveChangesAsync();
        }

        private async Task<string> StoredHashAsync(string email)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ResearchHubDbContext>();
            return await db.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync();
        }

        [Fact]
        public async Task LoggingIn_UpgradesAHashMadeWithFewerIterations_AndTheSamePasswordStillWorks()
        {
            await AddUserWithWeakHashAsync("upgrade1@example.com", "SecurePass123!");
            Assert.EndsWith(".1000", await StoredHashAsync("upgrade1@example.com"));

            var first = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("upgrade1@example.com", "SecurePass123!"));
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.EndsWith(".2000", await StoredHashAsync("upgrade1@example.com"));

            var second = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("upgrade1@example.com", "SecurePass123!"));
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        }

        [Fact]
        public async Task AWrongPassword_NeverUpgradesTheHash()
        {
            await AddUserWithWeakHashAsync("upgrade2@example.com", "SecurePass123!");

            var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("upgrade2@example.com", "WrongPass123!"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.EndsWith(".1000", await StoredHashAsync("upgrade2@example.com"));
        }
    }
}