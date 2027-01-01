using System.Globalization;
using System.Net;
using System.Net.Sockets;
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
        GetPartition(Normalize(httpContext.Connection.RemoteIpAddress), options.Value);

    /// <summary>
    /// The key one client is limited by. An IPv6 user controls a whole /64 block (2^64 addresses), so addresses in
    /// the same /64 share a limit; IPv4 (and IPv4-mapped) addresses are used as they are.
    /// </summary>
    public static string? Normalize(IPAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out _);
        bytes[8..].Clear();
        return $"{new IPAddress(bytes)}/64";
    }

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
