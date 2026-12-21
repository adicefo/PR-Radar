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

    /// <summary>
    /// Closed and merged pull requests updated at or after <paramref name="updatedSince"/>, most recently updated
    /// first. Pages are fetched only until they reach older pull requests, and at most <paramref name="maxPages"/>
    /// pages of 100.
    /// </summary>
    Task<IReadOnlyList<GitHubPullRequest>> GetClosedPullRequestsAsync(
        string accessToken,
        long repositoryId,
        DateTimeOffset updatedSince,
        int maxPages,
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

    /// <summary>
    /// How many comments still need attention, by pull request number: review threads that are not resolved, plus
    /// conversation comments that are not hidden and not from a bot. Pull requests GitHub cannot find are left out.
    /// Batched, so it costs about one request per 50 pull requests.
    /// </summary>
    Task<IReadOnlyDictionary<int, int>> GetUnresolvedThreadCountsAsync(
        string accessToken,
        string owner,
        string name,
        IReadOnlyCollection<int> numbers,
        CancellationToken cancellationToken);

    /// <summary>
    /// Repositories with pull requests by others that the token's user reviewed or was asked to review, from the 100
    /// most recently updated of each. Only repositories the user can see are returned.
    /// </summary>
    Task<IReadOnlyList<GitHubRepo>> GetReviewingRepositoriesAsync(string accessToken, CancellationToken cancellationToken);

    /// <summary>Numbers of the repository's open pull requests that <paramref name="login"/> has reviewed.</summary>
    Task<IReadOnlyList<int>> GetOpenPullRequestsReviewedByAsync(
        string accessToken,
        string owner,
        string name,
        string login,
        CancellationToken cancellationToken);
}
