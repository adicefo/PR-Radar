namespace PrRadar.Api.GitHub.Demo;

/// <summary>
/// Sends calls made with the guest demo token (<see cref="DemoGitHubApi.AccessToken"/>) to the demo data and every
/// other call to GitHub. Guests and real users share one app and one database: a guest's calls never reach GitHub,
/// and a real token never reaches the demo data.
/// </summary>
public sealed class GuestDemoGitHubApi(IGitHubApi gitHub, DemoGitHubApi demo) : IGitHubApi
{
    private IGitHubApi For(string accessToken) =>
        string.Equals(accessToken, DemoGitHubApi.AccessToken, StringComparison.Ordinal) ? demo : gitHub;

    public Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken) =>
        For(accessToken).GetCurrentUserAsync(accessToken, cancellationToken);

    public Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        For(accessToken).GetRepositoriesAsync(accessToken, cancellationToken);

    public Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
        string accessToken,
        long repositoryId,
        CancellationToken cancellationToken) =>
        For(accessToken).GetOpenPullRequestsAsync(accessToken, repositoryId, cancellationToken);

    public Task<IReadOnlyList<GitHubPullRequest>> GetClosedPullRequestsAsync(
        string accessToken,
        long repositoryId,
        DateTimeOffset updatedSince,
        int maxPages,
        CancellationToken cancellationToken) =>
        For(accessToken).GetClosedPullRequestsAsync(accessToken, repositoryId, updatedSince, maxPages, cancellationToken);

    public Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        For(accessToken).GetPullRequestFilesAsync(accessToken, repositoryId, number, cancellationToken);

    public Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        For(accessToken).GetPullRequestReviewsAsync(accessToken, repositoryId, number, cancellationToken);

    public Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
        string accessToken,
        long repositoryId,
        string commitSha,
        CancellationToken cancellationToken) =>
        For(accessToken).GetChecksAsync(accessToken, repositoryId, commitSha, cancellationToken);

    public Task<IReadOnlyDictionary<int, int>> GetUnresolvedThreadCountsAsync(
        string accessToken,
        string owner,
        string name,
        IReadOnlyCollection<int> numbers,
        CancellationToken cancellationToken) =>
        For(accessToken).GetUnresolvedThreadCountsAsync(accessToken, owner, name, numbers, cancellationToken);

    public Task<IReadOnlyList<GitHubRepo>> GetReviewingRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        For(accessToken).GetReviewingRepositoriesAsync(accessToken, cancellationToken);

    public Task<IReadOnlyList<int>> GetOpenPullRequestsReviewedByAsync(
        string accessToken,
        string owner,
        string name,
        string login,
        CancellationToken cancellationToken) =>
        For(accessToken).GetOpenPullRequestsReviewedByAsync(accessToken, owner, name, login, cancellationToken);
}
