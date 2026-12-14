using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using System.Globalization;

namespace PrRadar.Api.GitHub;

/// <summary>Turns GitHub failures into ProblemDetails responses with the right status code.</summary>
public sealed class GitHubExceptionHandler(
    IProblemDetailsService problemDetails,
    TimeProvider timeProvider,
    ILogger<GitHubExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        int status;
        string title;

        switch (exception)
        {
            case GitHubUnauthorizedException:
                logger.LogInformation("GitHub rejected the stored token; signing the user out");
                await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                status = StatusCodes.Status401Unauthorized;
                title = "GitHub access expired. Sign in again.";
                break;

            case GitHubRateLimitException rateLimit:
                logger.LogWarning("GitHub rate limit reached; resets at {ResetsAt}", rateLimit.ResetsAt);
                if (rateLimit.ResetsAt is { } resetsAt)
                {
                    var seconds = Math.Max(1, (int)Math.Ceiling((resetsAt - timeProvider.GetUtcNow()).TotalSeconds));
                    httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }
                status = StatusCodes.Status429TooManyRequests;
                title = "GitHub rate limit reached. Try again later.";
                break;

            case GitHubNotFoundException:
                status = StatusCodes.Status404NotFound;
                title = "GitHub could not find that repository, or you no longer have access to it.";
                break;

            case GitHubUnavailableException:
                logger.LogWarning(exception, "GitHub request failed");
                status = StatusCodes.Status502BadGateway;
                title = "GitHub could not complete the request.";
                break;

            default:
                return false;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title },
        });
    }
}
