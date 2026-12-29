namespace ResearchHub.API.Configuration;

public class RateLimitSettings
{
    public int WindowSeconds { get; set; } = 60;
    public int CredentialsPermitLimit { get; set; } = 10;
    public int LookupPermitLimit { get; set; } = 30;
    public int GlobalPermitLimit { get; set; } = 300;
}