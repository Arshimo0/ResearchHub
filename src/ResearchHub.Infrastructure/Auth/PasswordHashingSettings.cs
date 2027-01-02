namespace ResearchHub.Infrastructure.Auth;

public class PasswordHashingSettings
{
    /// <summary>PBKDF2-HMAC-SHA256 iterations for new hashes. OWASP's 2023 guidance for this algorithm is 600,000.</summary>
    public int Iterations { get; set; } = 600_000;
}