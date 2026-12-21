using Microsoft.Extensions.Caching.Memory;
using PrRadar.Api.GitHub;
using PrRadar.Api.Users;

namespace PrRadar.Api.Repos;

/// <summary>
/// Lists the signed-in user's repositories for the repo picker. This calls GitHub live (cached briefly per user)
/// because the list is per-user and small; PR data, which is large and shared, is synced in the background instead.
/// </summary>
public sealed class RepoService(
    IGitHubApi gitHub,
    IUserTokenStore tokens,
    IMemoryCache cache,
    ILogger<RepoService> logger)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Repositories the user belongs to, plus ones where they only review, most recently pushed first. When GitHub
    /// cannot say where they review, the rest of the list is still returned.
    /// </summary>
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
        var reviewing = await FindReviewingAsync(userId, accessToken, cancellationToken);

        var memberIds = repos.Select(r => r.Id).ToHashSet();
        var reviewingIds = (reviewing ?? []).Select(r => r.Id).ToHashSet();
        IReadOnlyList<RepoResponse> result = repos
            .Concat((reviewing ?? []).Where(r => !memberIds.Contains(r.Id)))
            .OrderByDescending(r => r.PushedAt ?? DateTimeOffset.MinValue)
            .Select(r => ToResponse(r, memberIds.Contains(r.Id), reviewingIds.Contains(r.Id)))
            .ToList();

        // An incomplete list is not kept, so the missing repositories are back as soon as GitHub is.
        if (reviewing is not null)
        {
            cache.Set(cacheKey, result, CacheDuration);
        }

        return result;
    }

    /// <summary>Null when GitHub failed. The search has its own rate limit, so hitting it must not hide the list.</summary>
    private async Task<IReadOnlyList<GitHubRepo>?> FindReviewingAsync(
        int userId,
        string accessToken,
        CancellationToken cancellationToken)
    {
        try
        {
            return await gitHub.GetReviewingRepositoriesAsync(accessToken, cancellationToken);
        }
        catch (Exception ex) when (ex is GitHubUnavailableException or GitHubRateLimitException or GitHubNotFoundException)
        {
            logger.LogWarning(ex, "Could not find the repositories user {UserId} reviews in", userId);
            return null;
        }
    }

    private static RepoResponse ToResponse(GitHubRepo repo, bool isMember, bool isReviewer) => new(
        repo.Id,
        repo.Owner,
        repo.Name,
        repo.FullName,
        repo.Description,
        repo.IsPrivate,
        repo.Language,
        repo.DefaultBranch,
        repo.HtmlUrl,
        repo.PushedAt,
        isMember,
        isReviewer);
}
