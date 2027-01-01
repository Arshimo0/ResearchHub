namespace ResearchHub.API.Configuration;

public class RefreshTokenSettings
{
    /// <summary>
    /// How long after a refresh token is used a second presentation of it counts as two tabs racing,
    /// not as theft.
    /// </summary>
    public int ReuseGraceSeconds { get; set; } = 10;
}