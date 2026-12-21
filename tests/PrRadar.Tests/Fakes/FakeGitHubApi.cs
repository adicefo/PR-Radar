using PrRadar.Api.GitHub;

namespace PrRadar.Tests.Fakes;

/// <summary>
/// An in-memory GitHub. Every call is recorded in <see cref="Calls"/> (for example "files:7"), so tests can check
/// what sync fetched. <see cref="FailWith"/> makes a named call throw, to simulate rate limits and outages.
/// </summary>
internal sealed class FakeGitHubApi : IGitHubApi
{
    public List<GitHubRepo> Repos { get; } = [];

    public List<GitHubPullRequest> OpenPullRequests { get; set; } = [];

    /// <summary>Closed and merged pull requests, in any order; the fake sorts and filters them like GitHub.</summary>
    public List<GitHubPullRequest> ClosedPullRequests { get; set; } = [];

    /// <summary>The updatedSince of each closed-list call, so tests can check how far back sync looked.</summary>
    public List<DateTimeOffset> ClosedSince { get; } = [];

    public Dictionary<int, IReadOnlyList<GitHubPullRequestFile>> Files { get; } = [];

    public Dictionary<int, IReadOnlyList<GitHubReview>> Reviews { get; } = [];

    /// <summary>Checks by commit SHA.</summary>
    public Dictionary<string, IReadOnlyList<GitHubCheck>> Checks { get; } = [];

    /// <summary>Unresolved review threads by pull request number; missing numbers have none.</summary>
    public Dictionary<int, int> UnresolvedThreads { get; } = [];

    /// <summary>Repositories the search for reviewed pull requests finds.</summary>
    public List<GitHubRepo> ReviewingRepos { get; } = [];

    /// <summary>Login to the open pull requests they reviewed.</summary>
    public Dictionary<string, IReadOnlyList<int>> ReviewedBy { get; } = [];

    /// <summary>Tokens GitHub rejects as revoked.</summary>
    public HashSet<string> RejectedTokens { get; } = [];

    /// <summary>Tokens whose user cannot see the repository (lost access): GitHub answers 404.</summary>
    public HashSet<string> HiddenFromTokens { get; } = [];

    /// <summary>Call name to the exception it throws, such as "files:2".</summary>
    public Dictionary<string, Exception> FailWith { get; } = [];

    public List<string> Calls { get; } = [];

    public List<string> TokensUsed { get; } = [];

    public Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        Respond<IReadOnlyList<GitHubRepo>>("repos", accessToken, Repos.ToList());

    public Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
        string accessToken, long repositoryId, CancellationToken cancellationToken) =>
        Respond<IReadOnlyList<GitHubPullRequest>>("pulls", accessToken, OpenPullRequests.ToList());

    public Task<IReadOnlyList<GitHubPullRequest>> GetClosedPullRequestsAsync(
        string accessToken, long repositoryId, DateTimeOffset updatedSince, int maxPages, CancellationToken cancellationToken)
    {
        ClosedSince.Add(updatedSince);
        return Respond<IReadOnlyList<GitHubPullRequest>>(
            "closed",
            accessToken,
            ClosedPullRequests
                .Where(p => p.UpdatedAt >= updatedSince)
                .OrderByDescending(p => p.UpdatedAt)
                .Take(maxPages * 100)
                .ToList());
    }

    public Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
        string accessToken, long repositoryId, int number, CancellationToken cancellationToken) =>
        Respond($"files:{number}", accessToken, Files.GetValueOrDefault(number) ?? []);

    public Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
        string accessToken, long repositoryId, int number, CancellationToken cancellationToken) =>
        Respond($"reviews:{number}", accessToken, Reviews.GetValueOrDefault(number) ?? []);

    public Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
        string accessToken, long repositoryId, string commitSha, CancellationToken cancellationToken) =>
        Respond($"checks:{commitSha}", accessToken, Checks.GetValueOrDefault(commitSha) ?? []);

    public Task<IReadOnlyDictionary<int, int>> GetUnresolvedThreadCountsAsync(
        string accessToken, string owner, string name, IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Respond<IReadOnlyDictionary<int, int>>(
            "threads", accessToken, numbers.ToDictionary(n => n, n => UnresolvedThreads.GetValueOrDefault(n)));

    public Task<IReadOnlyList<GitHubRepo>> GetReviewingRepositoriesAsync(
        string accessToken, CancellationToken cancellationToken) =>
        Respond<IReadOnlyList<GitHubRepo>>("reviewing", accessToken, ReviewingRepos.ToList());

    public Task<IReadOnlyList<int>> GetOpenPullRequestsReviewedByAsync(
        string accessToken, string owner, string name, string login, CancellationToken cancellationToken) =>
        Respond($"reviewed-by:{login}", accessToken, ReviewedBy.GetValueOrDefault(login) ?? []);

    private Task<T> Respond<T>(string call, string accessToken, T result)
    {
        Calls.Add(call);
        TokensUsed.Add(accessToken);

        if (RejectedTokens.Contains(accessToken))
        {
            throw new GitHubUnauthorizedException();
        }

        if (HiddenFromTokens.Contains(accessToken) && call is not ("repos" or "reviewing"))
        {
            throw new GitHubNotFoundException();
        }

        if (FailWith.TryGetValue(call, out var exception))
        {
            throw exception;
        }

        return Task.FromResult(result);
    }
}
