using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace PrRadar.Api.Database;

/// <summary>
/// Answers 503 when PostgreSQL cannot be reached, so no exception details leave the server. A browser navigating
/// to an API address (such as sign-in) is sent to the app instead, which shows its "unavailable" page.
/// </summary>
public sealed class DatabaseUnavailableExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<DatabaseUnavailableExceptionHandler> logger) : IExceptionHandler
{
    public const string Title = "PR Radar is temporarily unavailable. Please try again in a few minutes.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (!IsDatabaseUnavailable(exception))
        {
            return false;
        }

        logger.LogError(exception, "The database is unreachable");

        if (IsPageNavigation(httpContext.Request))
        {
            httpContext.Response.Redirect("/");
            return true;
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        // No Exception in the context: nothing about it may reach the response.
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status503ServiceUnavailable, Title = Title },
        });
    }

    // EF Core and Data Protection wrap the Npgsql error, so look through the inner exceptions.
    private static bool IsDatabaseUnavailable(Exception? exception) =>
        exception is not null
        && (exception is NpgsqlException { IsTransient: true } || IsDatabaseUnavailable(exception.InnerException));

    private static bool IsPageNavigation(HttpRequest request) =>
        HttpMethods.IsGet(request.Method)
        && request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
}
