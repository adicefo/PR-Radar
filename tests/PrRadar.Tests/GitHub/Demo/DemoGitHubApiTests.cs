using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Api.GitHub.Demo;
using PrRadar.Api.Repos;
using PrRadar.Api.Sync;
using PrRadar.Core.Models;
using PrRadar.Data;
using PrRadar.Data.Entities;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.GitHub.Demo;

/// <summary>Runs the real sync against the demo data, so every scenario the demo promises actually shows up.</summary>
[Collection(PostgresCollection.Name)]
public sealed class DemoGitHubApiTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture postgres;
    private readonly TestTimeProvider time = new(Start);
    private readonly DemoGitHubApi gitHub;
    private readonly FakeTokenStore tokens = [];
    private readonly MemoryCache repoCache = new(new MemoryCacheOptions());
    private readonly List<PrRadarDbContext> serviceContexts = [];
    private string connectionString = string.Empty;
    private int userId;

    public DemoGitHubApiTests(PostgresFixture postgres)
    {
        this.postgres = postgres;
        gitHub = new DemoGitHubApi(time);
    }

    public async Task InitializeAsync()
    {
        connectionString = await postgres.CreateDatabaseAsync();
        await using var db = Db();
        var user = new User
        {
            GitHubId = DemoGitHubScenario.User.Id,
            Login = DemoGitHubScenario.Login,
            EncryptedAccessToken = "not-used",
            GrantedScopes = "repo",
            CreatedAt = Start,
            LastLoginAt = Start,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        userId = user.Id;
        tokens[userId] = "any-token";
    }

    public async Task DisposeAsync()
    {
        foreach (var context in serviceContexts)
        {
            await context.DisposeAsync();
        }

        repoCache.Dispose();
    }

    [Fact]
    public async Task Signs_everyone_in_as_the_demo_user()
    {
        var user = await gitHub.GetCurrentUserAsync("real-token", CancellationToken.None);

        Assert.Equal(DemoGitHubScenario.User, user);
    }

    [Fact]
    public async Task Lists_own_repositories_and_repositories_the_user_reviews_in()
    {
        var repos = await new RepoService(gitHub, tokens, repoCache, NullLogger<RepoService>.Instance)
            .ListForUserAsync(userId, CancellationToken.None);

        Assert.Equal(
            [
                ("demo-user/payments-api", true, true),
                ("acme/platform", false, true),
                ("demo-user/web-dashboard", true, false),
                ("acme/mobile-app", false, true),
                ("demo-user/empty-sandbox", true, false),
                ("demo-user/legacy-billing", true, false),
            ],
            repos.Select(r => (r.FullName, r.IsMember, r.IsReviewer)));
    }

    [Fact]
    public async Task A_reviewer_repository_stores_only_the_pull_requests_the_user_reviews()
    {
        await SyncAsync("acme", "platform");

        await using var db = Db();
        Assert.Equal([301, 302, 303], await OpenNumbersAsync(db));
        Assert.True((await db.TrackedRepositoryUsers.SingleAsync()).ReviewerOnly);
        var lint = (await db.PullRequests.Include(p => p.Checks).SingleAsync(p => p.Number == 301)).Checks.Single(c => c.Name == "lint");
        Assert.Equal((CheckOutcome.Failed, "Failed: golangci-lint found 4 issues"), (lint.Outcome, lint.FailureReason));
    }

    [Fact]
    public async Task Own_repository_stores_every_open_pull_request_with_its_comment_count_and_the_closed_history()
    {
        await SyncAsync("demo-user", "payments-api");

        await using var db = Db();
        Assert.Equal([41, 42, 43, 44, 45, 46], await OpenNumbersAsync(db));
        Assert.Equal(3, (await db.PullRequests.SingleAsync(p => p.Number == 41)).UnresolvedThreads);
        Assert.Equal(
            [(38, PullRequestState.Merged), (39, PullRequestState.Closed), (40, PullRequestState.Merged)],
            (await db.PullRequests.Where(p => p.State != PullRequestState.Open).OrderBy(p => p.Number).ToListAsync())
                .Select(p => (p.Number, p.State)));
    }

    [Fact]
    public async Task Ci_finishes_and_a_pull_request_merges_while_the_app_runs()
    {
        await SyncAsync("demo-user", "payments-api");

        time.Now = Start + DemoGitHubScenario.MergeAfter;
        await SyncAsync("demo-user", "payments-api");

        await using var db = Db();
        Assert.Equal([41, 42, 43, 44, 46], await OpenNumbersAsync(db));
        Assert.Equal(PullRequestState.Merged, (await db.PullRequests.SingleAsync(p => p.Number == 45)).State);
        var tests = (await db.PullRequests.Include(p => p.Checks).SingleAsync(p => p.Number == 43)).Checks.Single(c => c.Name == "unit-tests");
        Assert.Equal(CheckOutcome.Failed, tests.Outcome);
    }

    [Fact]
    public async Task A_failing_comment_count_leaves_the_count_unknown_and_the_sync_succeeds()
    {
        var outcome = await SyncAsync("acme", "mobile-app");

        Assert.Equal(1, outcome.OpenPullRequests);
        await using var db = Db();
        Assert.Null((await db.PullRequests.SingleAsync()).UnresolvedThreads);
    }

    [Fact]
    public async Task A_repository_GitHub_cannot_find_loses_the_users_link()
    {
        await Assert.ThrowsAsync<GitHubNotFoundException>(() =>
            CreateService().TrackAndSyncAsync(userId, "demo-user", "legacy-billing", CancellationToken.None));

        await using var db = Db();
        Assert.Empty(await db.TrackedRepositoryUsers.ToListAsync());
        Assert.NotNull((await db.TrackedRepositories.SingleAsync()).LastSyncError);
    }

    private async Task<RepoSyncResult> SyncAsync(string owner, string name)
    {
        var outcome = await CreateService().TrackAndSyncAsync(userId, owner, name, CancellationToken.None);
        Assert.NotNull(outcome);
        return outcome.Value.Result;
    }

    private static Task<List<int>> OpenNumbersAsync(PrRadarDbContext db) =>
        db.PullRequests.Where(p => p.State == PullRequestState.Open).Select(p => p.Number).OrderBy(n => n).ToListAsync();

    private PullRequestSyncService CreateService()
    {
        var db = Db();
        serviceContexts.Add(db);
        return new PullRequestSyncService(
            db,
            gitHub,
            tokens,
            new RepoService(gitHub, tokens, repoCache, NullLogger<RepoService>.Instance),
            new GitHubRateLimitGate(time),
            new RepositorySyncLocks(),
            time,
            Options.Create(new SyncOptions()),
            NullLogger<PullRequestSyncService>.Instance);
    }

    private PrRadarDbContext Db() => PostgresFixture.CreateContext(connectionString);
}
