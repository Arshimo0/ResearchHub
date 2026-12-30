using ResearchHub.Domain.Entities;

namespace ResearchHub.Application.Auth;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) GenerateAccessToken(User user);
    string GenerateRefreshToken();

    /// <summary>The value stored in place of a refresh token. A hash cannot be turned back into the token.</summary>
    string HashRefreshToken(string token);
}