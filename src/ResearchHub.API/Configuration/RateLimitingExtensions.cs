using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ResearchHub.API.Configuration;

public static class RateLimitingExtensions
{
    public const string CredentialsPolicy = "credentials";
    public const string LookupPolicy = "lookup";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitSettings>().BindConfiguration("RateLimiting");
        services.AddRateLimiter(_ => { });

        // Configured through DI so the settings are read when the app starts, not while Program.cs runs.
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitSettings>>((options, settings) =>
        {
            var s = settings.Value;
            var window = TimeSpan.FromSeconds(Math.Max(1, s.WindowSeconds));

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => Window(s.GlobalPermitLimit, window)));

            options.AddPolicy(CredentialsPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(IpKey(context), _ => Window(s.CredentialsPermitLimit, window)));

            options.AddPolicy(LookupPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => Window(s.LookupPermitLimit, window)));
        });

        return services;
    }

    private static FixedWindowRateLimiterOptions Window(int permitLimit, TimeSpan window) => new()
    {
        PermitLimit = Math.Max(1, permitLimit),
        Window = window,
        QueueLimit = 0,
    };

    private static string IpKey(HttpContext context) =>
        $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

    // The signed-in user when there is one, otherwise the IP address.
    private static string ClientKey(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        return userId is null ? IpKey(context) : $"user:{userId}";
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "application/problem+json";

        var detail = "Too many requests. Please slow down and try again shortly.";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            response.Headers["Retry-After"] = seconds.ToString(CultureInfo.InvariantCulture);
            detail = $"Too many requests. Try again in {seconds} seconds.";
        }

        var body = new Dictionary<string, object?>
        {
            ["title"] = "Too Many Requests",
            ["status"] = StatusCodes.Status429TooManyRequests,
            ["traceId"] = context.HttpContext.TraceIdentifier,
            ["detail"] = detail,
        };

        await response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions), cancellationToken);
    }
}