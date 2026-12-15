using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PrRadar.Api.Auth;

namespace PrRadar.Api.Sync;

/// <summary>
/// Limits how often one user can start a manual sync. Each sync holds a request open and can make many GitHub
/// calls on the user's token, so repeated clicks or a script must not be able to burn through their budget.
/// The limit is per user (across all repositories) or per user and repository, as
/// <see cref="SyncOptions.ManualSyncLimitScope"/> says, and in memory (one API instance).
/// </summary>
public static class ManualSyncRateLimit
{
    public const string PolicyName = "manual-sync";

    public static IServiceCollection AddManualSyncRateLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(PolicyName, context =>
                GetPartition(context, context.RequestServices.GetRequiredService<IOptions<SyncOptions>>().Value));
            limiter.OnRejected = OnRejectedAsync;
        });
        return services;
    }

    /// <summary>
    /// A fixed window per signed-in user, or per user and repository. Requests without a user are not limited
    /// here: the endpoint requires sign-in, so they are refused with 401 before they reach the limiter.
    /// </summary>
    public static RateLimitPartition<string> GetPartition(HttpContext context, SyncOptions options)
    {
        if (context.User.GetUserId() is not { } userId)
        {
            return RateLimitPartition.GetNoLimiter("anonymous");
        }

        var key = $"user:{userId.ToString(CultureInfo.InvariantCulture)}";
        if (options.ManualSyncLimitScope == ManualSyncLimitScope.UserAndRepo)
        {
            // GitHub names are case-insensitive, so "Acme/API" and "acme/api" share one limit.
            var owner = Convert.ToString(context.GetRouteValue("owner"), CultureInfo.InvariantCulture) ?? string.Empty;
            var name = Convert.ToString(context.GetRouteValue("name"), CultureInfo.InvariantCulture) ?? string.Empty;
            key += $":repo:{owner.ToLowerInvariant()}/{name.ToLowerInvariant()}";
        }

        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.ManualSyncPermitLimit,
                Window = TimeSpan.FromSeconds(options.ManualSyncWindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
    }

    /// <summary>Answers 429 with Retry-After and a ProblemDetails title the web app shows as is.</summary>
    public static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        var title = "Too many sync requests. Try again in a minute.";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            title = $"Too many sync requests. Try again in {seconds} second{(seconds == 1 ? "" : "s")}.";
        }

        var problemDetails = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = title },
        });
    }
}
