using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using PrRadar.Api.Auth;

namespace PrRadar.Api.Pulls;

public static class PullRequestEndpoints
{
    public static IServiceCollection AddPullRequests(this IServiceCollection services)
    {
        services.AddScoped<PullRequestReadService>();
        return services;
    }

    public static IEndpointRouteBuilder MapPullRequestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Pull requests").RequireAuthorization();

        group.MapGet("repos/{owner}/{name}/pulls", ListForRepoAsync);
        group.MapGet("pulls/{id:int}", GetAsync);

        return app;
    }

    /// <summary>
    /// The repository's open pull requests, scored with the user's settings, highest score first. 404 when the user
    /// does not track the repository (track it with <c>POST /api/repos/{owner}/{name}/sync</c>).
    /// </summary>
    private static async Task<Results<Ok<RepoPullRequestsResponse>, NotFound, UnauthorizedHttpResult>> ListForRepoAsync(
        string owner,
        string name,
        ClaimsPrincipal principal,
        PullRequestReadService pulls,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return await pulls.ListForRepoAsync(userId, owner, name, cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();
    }

    /// <summary>One pull request with its score breakdown. 404 when it does not exist or the user cannot see it.</summary>
    private static async Task<Results<Ok<PullRequestDetailResponse>, NotFound, UnauthorizedHttpResult>> GetAsync(
        int id,
        ClaimsPrincipal principal,
        PullRequestReadService pulls,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return await pulls.GetAsync(userId, id, cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();
    }
}
