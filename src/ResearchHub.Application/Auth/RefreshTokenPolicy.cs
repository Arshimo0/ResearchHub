namespace ResearchHub.Application.Auth;

public record RefreshTokenPolicy(TimeSpan ReuseGracePeriod);