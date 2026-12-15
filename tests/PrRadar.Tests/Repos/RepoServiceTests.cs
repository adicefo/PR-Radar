using Microsoft.Extensions.Caching.Memory;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Users;

namespace PrRadar.Tests.Repos;

public sealed class RepoServiceTests
{
    private static readonly GitHubRepo SampleRepo = new(
        Id: 7,
        Owner: "acme",
        Name: "api",
        FullName: "acme/api",
        Description: "The API",
        IsPrivate: true,
        Language: "C#",
        DefaultBranch: "main",
        HtmlUrl: "https://github.com/acme/api",
        PushedAt: new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Maps_every_field_using_the_users_token()
    {
        var gitHub = new FakeGitHubApi([SampleRepo]);
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        var repos = await service.ListForUserAsync(1, CancellationToken.None);

        var repo = Assert.Single(repos);
        Assert.Equal(
            new RepoResponse(7, "acme", "api", "acme/api", "The API", true, "C#", "main",
                "https://github.com/acme/api", SampleRepo.PushedAt),
            repo);
        Assert.Equal(["token-1"], gitHub.TokensUsed);
    }

    [Fact]
    public async Task Returns_an_empty_list_when_the_user_has_no_repos()
    {
        var service = CreateService(new FakeGitHubApi([]), new FakeTokenStore { [1] = "token-1" });

        Assert.Empty(await service.ListForUserAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Caches_the_list_so_a_second_call_does_not_hit_GitHub()
    {
        var gitHub = new FakeGitHubApi([SampleRepo]);
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        await service.ListForUserAsync(1, CancellationToken.None);
        await service.ListForUserAsync(1, CancellationToken.None);

        Assert.Single(gitHub.TokensUsed);
    }

    [Fact]
    public async Task Keeps_each_users_cache_separate()
    {
        var gitHub = new FakeGitHubApi([SampleRepo]);
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1", [2] = "token-2" });

        await service.ListForUserAsync(1, CancellationToken.None);
        await service.ListForUserAsync(2, CancellationToken.None);

        Assert.Equal(["token-1", "token-2"], gitHub.TokensUsed);
    }

    [Fact]
    public async Task Throws_unauthorized_when_the_user_has_no_usable_token()
    {
        var gitHub = new FakeGitHubApi([SampleRepo]);
        var service = CreateService(gitHub, new FakeTokenStore());

        await Assert.ThrowsAsync<GitHubUnauthorizedException>(
            () => service.ListForUserAsync(1, CancellationToken.None));
        Assert.Empty(gitHub.TokensUsed);
    }

    private static RepoService CreateService(IGitHubApi gitHub, IUserTokenStore tokens) =>
        new(gitHub, tokens, new MemoryCache(new MemoryCacheOptions()));

    private sealed class FakeTokenStore : Dictionary<int, string>, IUserTokenStore
    {
        public Task<string?> GetAccessTokenAsync(int userId, CancellationToken cancellationToken) =>
            Task.FromResult(TryGetValue(userId, out var token) ? token : null);
    }

    private sealed class FakeGitHubApi(IReadOnlyList<GitHubRepo> repos) : IGitHubApi
    {
        public List<string> TokensUsed { get; } = [];

        public Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken)
        {
            TokensUsed.Add(accessToken);
            return Task.FromResult(repos);
        }

        public Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
            string accessToken, long repositoryId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GitHubPullRequest>> GetClosedPullRequestsAsync(
            string accessToken, long repositoryId, DateTimeOffset updatedSince, int maxPages, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
            string accessToken, long repositoryId, int number, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
            string accessToken, long repositoryId, int number, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
            string accessToken, long repositoryId, string commitSha, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
