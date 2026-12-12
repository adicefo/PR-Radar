using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using PrRadar.Api.Auth;

namespace PrRadar.Api.Repos;

public static class RepoEndpoints
{
    public static IServiceCollection AddRepos(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<RepoService>();
        return services;
    }

    public static IEndpointRouteBuilder MapRepoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/repos").WithTags("Repos").RequireAuthorization();

        group.MapGet("", ListMyReposAsync);

        return app;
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
}
