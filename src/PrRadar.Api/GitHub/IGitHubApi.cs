namespace PrRadar.Api.GitHub;

/// <summary>
/// The GitHub calls PR Radar makes. The rest of the app depends on this, not on Octokit, so tests can fake it.
/// Implementations throw <see cref="GitHubUnauthorizedException"/>, <see cref="GitHubRateLimitException"/>
/// or <see cref="GitHubUnavailableException"/> instead of Octokit exceptions.
/// </summary>
public interface IGitHubApi
{
    Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>All repositories the token's user can access, most recently pushed first. Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken);
}
