using Microsoft.Extensions.Caching.Memory;
using PrRadar.Api.GitHub;
using PrRadar.Api.Users;

namespace PrRadar.Api.Repos;

/// <summary>
/// Lists the signed-in user's repositories for the repo picker. This calls GitHub live (cached briefly per user)
/// because the list is per-user and small; PR data, which is large and shared, is synced in the background instead.
/// </summary>
public sealed class RepoService(IGitHubApi gitHub, IUserTokenStore tokens, IMemoryCache cache)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(2);

    public async Task<IReadOnlyList<RepoResponse>> ListForUserAsync(int userId, CancellationToken cancellationToken)
    {
        var cacheKey = $"repos:{userId}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<RepoResponse>? cached) && cached is not null)
        {
            return cached;
        }

        var accessToken = await tokens.GetAccessTokenAsync(userId, cancellationToken)
            ?? throw new GitHubUnauthorizedException();

        var repos = await gitHub.GetRepositoriesAsync(accessToken, cancellationToken);
        IReadOnlyList<RepoResponse> result = repos
            .Select(r => new RepoResponse(
                r.Id,
                r.Owner,
                r.Name,
                r.FullName,
                r.Description,
                r.IsPrivate,
                r.Language,
                r.DefaultBranch,
                r.HtmlUrl,
                r.PushedAt))
            .ToList();

        cache.Set(cacheKey, result, CacheDuration);
        return result;
    }
}
