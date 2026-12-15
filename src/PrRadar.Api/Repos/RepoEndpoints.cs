using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using PrRadar.Api.Auth;
using PrRadar.Api.Sync;

namespace PrRadar.Api.Repos;

public static class RepoEndpoints
{
    public static IServiceCollection AddRepos(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<RepoService>();
        services.AddScoped<TrackedRepoService>();
        return services;
    }

    public static IEndpointRouteBuilder MapRepoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/repos").WithTags("Repos").RequireAuthorization();

        group.MapGet("", ListMyReposAsync);
        group.MapGet("tracked", ListTrackedReposAsync);
        group.MapPost("{owner}/{name}/sync", SyncRepoAsync).RequireRateLimiting(ManualSyncRateLimit.PolicyName);
        group.MapDelete("{owner}/{name}/track", UntrackRepoAsync);

        return app;
    }

    /// <summary>Repositories the signed-in user tracks, with their sync state. Read from the database only.</summary>
    private static async Task<Results<Ok<IReadOnlyList<TrackedRepoResponse>>, UnauthorizedHttpResult>> ListTrackedReposAsync(
        ClaimsPrincipal principal,
        TrackedRepoService tracked,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await tracked.ListForUserAsync(userId, cancellationToken));
    }

    /// <summary>Stops tracking the repository for the signed-in user. 404 when they do not track it.</summary>
    private static async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> UntrackRepoAsync(
        string owner,
        string name,
        ClaimsPrincipal principal,
        TrackedRepoService tracked,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return await tracked.UntrackAsync(userId, owner, name, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<IReadOnlyList<RepoResponse>>, UnauthorizedHttpResult>> ListMyReposAsync(
        ClaimsPrincipal principal,
        RepoService repos,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await repos.ListForUserAsync(userId, cancellationToken));
    }

    /// <summary>
    /// Starts tracking the repository for the signed-in user and fetches its open pull requests now.
    /// 404 when the user cannot see the repository on GitHub; 429 with Retry-After while their token is rate limited.
    /// </summary>
    private static async Task<Results<Ok<RepoSyncResponse>, NotFound, UnauthorizedHttpResult>> SyncRepoAsync(
        string owner,
        string name,
        ClaimsPrincipal principal,
        PullRequestSyncService sync,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        if (await sync.TrackAndSyncAsync(userId, owner, name, cancellationToken) is not var (repo, result))
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new RepoSyncResponse(
            repo.FullName,
            result.OpenPullRequests,
            result.DetailsRefreshed,
            result.ChecksRefreshed,
            result.Removed,
            result.SyncedAt));
    }
}
