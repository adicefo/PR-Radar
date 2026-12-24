namespace PrRadar.Api.GitHub.Demo;

/// <summary>
/// Answers every GitHub call from <see cref="DemoGitHubScenario"/> instead of calling GitHub. Whoever signs in
/// becomes the demo user; their real token is never used. Registered only in demo mode.
/// </summary>
public sealed class DemoGitHubApi : IGitHubApi
{
    private readonly TimeProvider timeProvider;
    private readonly IReadOnlyList<DemoRepository> repositories;

    public DemoGitHubApi(TimeProvider timeProvider)
    {
        this.timeProvider = timeProvider;
        repositories = DemoGitHubScenario.Create(timeProvider.GetUtcNow());
    }

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    public Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken) =>
        Task.FromResult(DemoGitHubScenario.User);

    public Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        Repos(r => r.IsMember);

    public Task<IReadOnlyList<GitHubRepo>> GetReviewingRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        Repos(r => r.IsReviewing);

    public Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
        string accessToken,
        long repositoryId,
        CancellationToken cancellationToken)
    {
        var repo = Find(repositoryId);
        var now = Now;
        IReadOnlyList<GitHubPullRequest> open = repo.PullRequests
            .Where(p => p.IsOpenAt(now))
            .Select(p => p.At(now))
            .ToList();
        return Task.FromResult(open);
    }

    public Task<IReadOnlyList<GitHubPullRequest>> GetClosedPullRequestsAsync(
        string accessToken,
        long repositoryId,
        DateTimeOffset updatedSince,
        int maxPages,
        CancellationToken cancellationToken)
    {
        var repo = Find(repositoryId);
        var now = Now;
        IReadOnlyList<GitHubPullRequest> closed = repo.PullRequests
            .Where(p => !p.IsOpenAt(now))
            .Select(p => p.At(now))
            .Where(p => p.UpdatedAt >= updatedSince)
            .OrderByDescending(p => p.UpdatedAt)
            .ToList();
        return Task.FromResult(closed);
    }

    public Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        Task.FromResult(FindPullRequest(repositoryId, number).Files);

    public Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        Task.FromResult(FindPullRequest(repositoryId, number).Reviews);

    public Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
        string accessToken,
        long repositoryId,
        string commitSha,
        CancellationToken cancellationToken)
    {
        var pullRequest = Find(repositoryId).PullRequests.FirstOrDefault(p => p.PullRequest.HeadSha == commitSha)
            ?? throw new GitHubNotFoundException();
        return Task.FromResult(pullRequest.ChecksAt(Now));
    }

    public Task<IReadOnlyDictionary<int, int>> GetUnresolvedThreadCountsAsync(
        string accessToken,
        string owner,
        string name,
        IReadOnlyCollection<int> numbers,
        CancellationToken cancellationToken)
    {
        var repo = Find(owner, name);
        if (repo.CommentCountFails)
        {
            throw new GitHubUnavailableException(new HttpRequestException("Demo: the GraphQL comment count failed."));
        }

        IReadOnlyDictionary<int, int> counts = repo.PullRequests
            .Where(p => numbers.Contains(p.PullRequest.Number))
            .ToDictionary(p => p.PullRequest.Number, p => p.UnresolvedComments);
        return Task.FromResult(counts);
    }

    public Task<IReadOnlyList<int>> GetOpenPullRequestsReviewedByAsync(
        string accessToken,
        string owner,
        string name,
        string login,
        CancellationToken cancellationToken)
    {
        var repo = Find(owner, name);
        IReadOnlyList<int> numbers = string.Equals(login, DemoGitHubScenario.Login, StringComparison.OrdinalIgnoreCase)
            ? repo.ReviewedByDemoUser
            : [];
        return Task.FromResult(numbers);
    }

    private Task<IReadOnlyList<GitHubRepo>> Repos(Func<DemoRepository, bool> predicate)
    {
        IReadOnlyList<GitHubRepo> repos = repositories
            .Where(predicate)
            .Select(r => r.Repo)
            .OrderByDescending(r => r.PushedAt)
            .ToList();
        return Task.FromResult(repos);
    }

    private DemoRepository Find(long repositoryId)
    {
        var repo = repositories.FirstOrDefault(r => r.Repo.Id == repositoryId);
        return repo is null || repo.NotFound ? throw new GitHubNotFoundException() : repo;
    }

    private DemoRepository Find(string owner, string name)
    {
        var repo = repositories.FirstOrDefault(r =>
            string.Equals(r.Repo.Owner, owner, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(r.Repo.Name, name, StringComparison.OrdinalIgnoreCase));
        return repo is null || repo.NotFound ? throw new GitHubNotFoundException() : repo;
    }

    private DemoPullRequest FindPullRequest(long repositoryId, int number) =>
        Find(repositoryId).PullRequests.FirstOrDefault(p => p.PullRequest.Number == number)
            ?? throw new GitHubNotFoundException();
}
