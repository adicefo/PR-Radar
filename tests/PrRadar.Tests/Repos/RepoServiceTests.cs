using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Users;
using PrRadar.Tests.Fakes;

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
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo } };
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        var repos = await service.ListForUserAsync(1, CancellationToken.None);

        var repo = Assert.Single(repos);
        Assert.Equal(
            new RepoResponse(7, "acme", "api", "acme/api", "The API", true, "C#", "main",
                "https://github.com/acme/api", SampleRepo.PushedAt, IsMember: true, IsReviewer: false),
            repo);
        Assert.Equal(["token-1"], gitHub.TokensUsed.Distinct());
    }

    [Fact]
    public async Task Returns_an_empty_list_when_the_user_has_no_repos()
    {
        var service = CreateService(new FakeGitHubApi(), new FakeTokenStore { [1] = "token-1" });

        Assert.Empty(await service.ListForUserAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Caches_the_list_so_a_second_call_does_not_hit_GitHub()
    {
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo } };
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        await service.ListForUserAsync(1, CancellationToken.None);
        await service.ListForUserAsync(1, CancellationToken.None);

        Assert.Equal(["repos", "reviewing"], gitHub.Calls);
    }

    [Fact]
    public async Task Keeps_each_users_cache_separate()
    {
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo } };
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1", [2] = "token-2" });

        await service.ListForUserAsync(1, CancellationToken.None);
        await service.ListForUserAsync(2, CancellationToken.None);

        Assert.Equal(["token-1", "token-2"], gitHub.TokensUsed.Distinct());
    }

    [Fact]
    public async Task Throws_unauthorized_when_the_user_has_no_usable_token()
    {
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo } };
        var service = CreateService(gitHub, new FakeTokenStore());

        await Assert.ThrowsAsync<GitHubUnauthorizedException>(
            () => service.ListForUserAsync(1, CancellationToken.None));
        Assert.Empty(gitHub.TokensUsed);
    }

    [Fact]
    public async Task Adds_repositories_the_user_only_reviews_in_and_flags_both_kinds()
    {
        var reviewed = SampleRepo with { Id = 8, Name = "web", FullName = "acme/web", PushedAt = SampleRepo.PushedAt!.Value.AddDays(1) };
        var other = SampleRepo with { Id = 9, Name = "docs", FullName = "acme/docs", PushedAt = null };
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo, other }, ReviewingRepos = { SampleRepo, reviewed } };
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        var repos = await service.ListForUserAsync(1, CancellationToken.None);

        Assert.Equal(
            [("acme/web", false, true), ("acme/api", true, true), ("acme/docs", true, false)],
            repos.Select(r => (r.FullName, r.IsMember, r.IsReviewer)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Still_lists_the_users_repositories_when_the_review_search_fails(bool rateLimited)
    {
        var gitHub = new FakeGitHubApi { Repos = { SampleRepo } };
        gitHub.FailWith["reviewing"] = rateLimited
            ? new GitHubRateLimitException(null)
            : new GitHubUnavailableException(new HttpRequestException("boom"));
        var service = CreateService(gitHub, new FakeTokenStore { [1] = "token-1" });

        Assert.Single(await service.ListForUserAsync(1, CancellationToken.None));

        // The incomplete list is not cached.
        gitHub.FailWith.Clear();
        gitHub.ReviewingRepos.Add(SampleRepo with { Id = 8 });
        Assert.Equal(2, (await service.ListForUserAsync(1, CancellationToken.None)).Count);
    }

    private static RepoService CreateService(IGitHubApi gitHub, IUserTokenStore tokens) =>
        new(gitHub, tokens, new MemoryCache(new MemoryCacheOptions()), NullLogger<RepoService>.Instance);
}
