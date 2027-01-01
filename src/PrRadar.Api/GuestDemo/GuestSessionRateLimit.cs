using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace PrRadar.Api.GuestDemo;

/// <summary>
/// Limits how many guest sessions one IP address can start per hour. Each session adds a user row, so without a limit
/// a script could fill the database. In memory (one API instance). Behind a proxy the address is the client's only
/// when forwarded headers are trusted (ASPNETCORE_FORWARDEDHEADERS_ENABLED, set on Render).
/// </summary>
public sealed class GuestSessionRateLimit(IOptions<GuestDemoOptions> options) : IRateLimiterPolicy<string>
{
    public const string PolicyName = "guest-session";

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        GetPartition(httpContext.Connection.RemoteIpAddress?.ToString(), options.Value);

    /// <summary>A fixed one-hour window per address. Requests without an address share one partition.</summary>
    public static RateLimitPartition<string> GetPartition(string? address, GuestDemoOptions options) =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"address:{address ?? "unknown"}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.SessionsPerHourPerAddress,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            });

    /// <summary>Answers 429 with Retry-After and a ProblemDetails title the web app shows as is.</summary>
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } = async (context, _) =>
    {
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        var title = "Too many demo sessions were started from your network. Try again later.";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            var minutes = Math.Max(1, (int)Math.Ceiling(seconds / 60.0));
            title = $"Too many demo sessions were started from your network. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.";
        }

        var problemDetails = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = title },
        });
    };
}
