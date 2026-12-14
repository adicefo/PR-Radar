namespace PrRadar.Api.GitHub;

/// <summary>
/// The GitHub calls PR Radar makes. The rest of the app depends on this, not on Octokit, so tests can fake it.
/// Implementations throw <see cref="GitHubUnauthorizedException"/>, <see cref="GitHubRateLimitException"/>,
/// <see cref="GitHubNotFoundException"/> or <see cref="GitHubUnavailableException"/> instead of Octokit exceptions.
/// </summary>
public interface IGitHubApi
{
    Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>All repositories the token's user can access, most recently pushed first. Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Every open pull request in the repository. Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
        string accessToken,
        long repositoryId,
        CancellationToken cancellationToken);

    /// <summary>The files a pull request changes (GitHub returns at most 3,000). Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken);

    /// <summary>A pull request's submitted reviews, oldest first. Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken);

    /// <summary>The latest check runs and commit statuses on a commit. Pages are fetched for you.</summary>
    Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
        string accessToken,
        long repositoryId,
        string commitSha,
        CancellationToken cancellationToken);
}
