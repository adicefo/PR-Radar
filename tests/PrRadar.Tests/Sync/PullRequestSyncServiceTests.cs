using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Sync;
using PrRadar.Core.Models;
using PrRadar.Data;
using PrRadar.Data.Entities;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.Sync;

[Collection(PostgresCollection.Name)]
public sealed class PullRequestSyncServiceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly GitHubRepo Repo = new(
        Id: 5001,
        Owner: "acme",
        Name: "api",
        FullName: "acme/api",
        Description: null,
        IsPrivate: true,
        Language: "C#",
        DefaultBranch: "main",
        HtmlUrl: "https://github.com/acme/api",
        PushedAt: Now);

    private readonly PostgresFixture postgres;
    private readonly FakeGitHubApi gitHub = new();
    private readonly FakeTokenStore tokens = [];
    private readonly TestTimeProvider time = new(Now);
    private readonly GitHubRateLimitGate rateLimits;
    private readonly RepositorySyncLocks locks = new();
    private readonly SyncOptions syncOptions = new();

    // Shared like the app's singleton cache, so the user's repository list is fetched once per test.
    private readonly MemoryCache repoCache = new(new MemoryCacheOptions());
    private readonly List<PrRadarDbContext> serviceContexts = [];
    private string connectionString = string.Empty;

    public PullRequestSyncServiceTests(PostgresFixture postgres)
    {
        this.postgres = postgres;
        rateLimits = new GitHubRateLimitGate(time);
        gitHub.Repos.Add(Repo);
    }

    public async Task InitializeAsync() => connectionString = await postgres.CreateDatabaseAsync();

    public async Task DisposeAsync()
    {
        foreach (var context in serviceContexts)
        {
            await context.DisposeAsync();
        }

        repoCache.Dispose();
    }

    [Fact]
    public async Task Saves_open_pull_requests_with_their_files_reviews_and_checks()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", requestedReviewers: ["bob"], labels: ["db"])];
        gitHub.Files[1] = [File("src/Migrations/0002.cs", 120, 4), File("src/App.cs", 10, 6, previousPath: "src/Old.cs")];
        gitHub.Reviews[1] = [new GitHubReview(900, "carol", ReviewState.ChangesRequested, Now.AddHours(-2))];
        gitHub.Checks["sha1"] = [new GitHubCheck("build", CheckOutcome.Failed, "https://ci/1", Now.AddHours(-1), "Timed out")];
        gitHub.UnresolvedThreads[1] = 2;

        var outcome = await CreateService().TrackAndSyncAsync(alice, "ACME", "Api", CancellationToken.None);

        Assert.NotNull(outcome);
        Assert.Equal("acme/api", outcome.Value.FullName);
        Assert.Equal(new RepoSyncResult(1, 1, 1, 0, Now), outcome.Value.Result);

        await using var db = Db();
        var tracked = await db.TrackedRepositories.Include(r => r.Users).SingleAsync();
        Assert.Equal((5001L, "acme", "api", true), (tracked.GitHubId, tracked.Owner, tracked.Name, tracked.IsPrivate));
        Assert.Equal(Now, tracked.LastSyncedAt);
        Assert.Null(tracked.LastSyncError);
        Assert.Equal([alice], tracked.Users.Select(u => u.UserId));

        var pr = await PullRequestsWithDetails(db).SingleAsync();
        Assert.Equal((1, "Pull request 1", "author", "sha1"), (pr.Number, pr.Title, pr.AuthorLogin, pr.HeadSha));
        Assert.Equal((130, 10, 2), (pr.Additions, pr.Deletions, pr.ChangedFiles));
        Assert.Equal(["bob"], pr.RequestedReviewers);
        Assert.Equal(["db"], pr.Labels);
        Assert.Equal(["src/App.cs", "src/Migrations/0002.cs"], pr.Files.Select(f => f.Path).Order());
        Assert.Equal("src/Old.cs", pr.Files.Single(f => f.Path == "src/App.cs").PreviousPath);
        var review = Assert.Single(pr.Reviews);
        Assert.Equal(("carol", ReviewState.ChangesRequested), (review.ReviewerLogin, review.State));
        var check = Assert.Single(pr.Checks);
        Assert.Equal(("build", CheckOutcome.Failed, "Timed out"), (check.Name, check.Outcome, check.FailureReason));
        Assert.Equal(2, pr.UnresolvedThreads);
        Assert.Equal(Now, pr.DetailsSyncedAt);
        Assert.Equal(Now, pr.ChecksSyncedAt);
    }

    [Fact]
    public async Task Does_not_fetch_anything_again_for_an_unchanged_pull_request_with_passing_checks()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.Checks["sha1"] = [new GitHubCheck("build", CheckOutcome.Passed, null, Now)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        gitHub.Calls.Clear();

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "threads", "closed"], gitHub.Calls);
        Assert.Equal((1, 0, 0), (outcome!.Value.Result.OpenPullRequests, outcome.Value.Result.DetailsRefreshed, outcome.Value.Result.ChecksRefreshed));
    }

    [Fact]
    public async Task Refetches_only_reviews_when_the_pull_request_was_updated_without_new_code()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.Files[1] = [File("a.cs", 1, 0)];
        gitHub.Reviews[1] = [new GitHubReview(1, "bob", ReviewState.Commented, Now.AddHours(-3))];
        gitHub.Checks["sha1"] = [new GitHubCheck("build", CheckOutcome.Passed, null, Now)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        // A review bumps updated_at; the code is the same.
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", updatedAt: Now.AddMinutes(5), title: "Renamed")];
        gitHub.Reviews[1] = [new GitHubReview(1, "bob", ReviewState.Commented, Now.AddHours(-3)), new GitHubReview(2, "bob", ReviewState.Approved, Now)];
        gitHub.Calls.Clear();

        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "reviews:1", "threads", "closed"], gitHub.Calls);
        await using var db = Db();
        var pr = await PullRequestsWithDetails(db).SingleAsync();
        Assert.Equal("Renamed", pr.Title);
        Assert.Equal(["a.cs"], pr.Files.Select(f => f.Path));
        Assert.Equal([ReviewState.Commented, ReviewState.Approved], pr.Reviews.OrderBy(r => r.GitHubId).Select(r => r.State));
    }

    [Fact]
    public async Task Replaces_files_when_new_code_is_pushed()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.Files[1] = [File("a.cs", 1, 0), File("b.cs", 1, 0)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha2", updatedAt: Now.AddMinutes(5))];
        gitHub.Files[1] = [File("c.cs", 7, 3)];
        gitHub.Calls.Clear();

        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "files:1", "reviews:1", "checks:sha2", "threads", "closed"], gitHub.Calls);
        await using var db = Db();
        var pr = await PullRequestsWithDetails(db).SingleAsync();
        Assert.Equal(["c.cs"], pr.Files.Select(f => f.Path));
        Assert.Equal((7, 3, 1), (pr.Additions, pr.Deletions, pr.ChangedFiles));
        Assert.Equal(1, await db.Set<PullRequestFile>().CountAsync()); // old rows deleted, not duplicated
    }

    [Fact]
    public async Task Fetches_checks_again_for_a_new_head_commit()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.Checks["sha1"] = [new GitHubCheck("build", CheckOutcome.Passed, null, Now)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha2", updatedAt: Now.AddMinutes(1))];
        gitHub.Checks["sha2"] = [new GitHubCheck("build", CheckOutcome.Pending, null, null)];
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Contains("checks:sha2", gitHub.Calls);
        await using var db = Db();
        Assert.Equal(CheckOutcome.Pending, (await PullRequestsWithDetails(db).SingleAsync()).Checks.Single().Outcome);
    }

    [Theory]
    [InlineData(CheckOutcome.Pending)]
    [InlineData(CheckOutcome.Failed)]
    public async Task Keeps_fetching_checks_that_are_running_or_failing(CheckOutcome outcome)
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.Checks["sha1"] = [new GitHubCheck("build", outcome, null, null)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.Checks["sha1"] = [new GitHubCheck("build", CheckOutcome.Passed, null, Now)];
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "checks:sha1", "threads", "closed"], gitHub.Calls);
        await using var db = Db();
        Assert.Equal(CheckOutcome.Passed, (await PullRequestsWithDetails(db).SingleAsync()).Checks.Single().Outcome);
    }

    [Theory]
    [InlineData(CheckOutcome.Pending)]
    [InlineData(CheckOutcome.Failed)]
    public async Task Backs_off_on_unsettled_checks_of_an_idle_pull_request(CheckOutcome outcome)
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", updatedAt: Now.AddDays(-3))];
        gitHub.Checks["sha1"] = [new GitHubCheck("deploy", outcome, null, null)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        // Idle for days: the next syncs within the back-off interval leave the checks alone...
        time.Now = Now + PullRequestSyncService.IdleChecksRecheckInterval - TimeSpan.FromMinutes(1);
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        Assert.Equal(["pulls", "threads", "closed"], gitHub.Calls);

        // ...and look again once it has passed, in case they were re-run.
        time.Now = Now + PullRequestSyncService.IdleChecksRecheckInterval;
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        Assert.Equal(["pulls", "checks:sha1", "threads", "closed"], gitHub.Calls);
    }

    [Fact]
    public async Task Stops_asking_for_missing_checks_a_day_after_the_last_update()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", updatedAt: Now.AddHours(-1))];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        Assert.Equal(["pulls", "checks:sha1", "threads", "closed"], gitHub.Calls);

        time.Now = Now.AddDays(1);
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        Assert.Equal(["pulls", "threads", "closed"], gitHub.Calls);
    }

    [Fact]
    public async Task Keeps_a_merged_pull_request_with_its_details_instead_of_deleting_it()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1"), PullRequest(2, sha: "sha2")];
        gitHub.Files[2] = [File("a.cs", 1, 0)];
        gitHub.Reviews[2] = [new GitHubReview(5, "bob", ReviewState.Approved, Now.AddMinutes(-30))];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        time.Now = Now.AddMinutes(15);
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.ClosedPullRequests = [Closed(2, closedAt: Now.AddMinutes(10), merged: true)];
        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(1, outcome!.Value.Result.Removed);
        Assert.Equal(1, outcome.Value.Result.OpenPullRequests);
        await using var db = Db();
        var merged = await PullRequestsWithDetails(db).SingleAsync(p => p.Number == 2);
        Assert.Equal(
            (PullRequestState.Merged, Now.AddMinutes(10), Now.AddMinutes(10)),
            (merged.State, merged.ClosedAt, merged.MergedAt));
        Assert.Equal(["a.cs"], merged.Files.Select(f => f.Path));
        Assert.Single(merged.Reviews);
        Assert.Equal(PullRequestState.Open, (await db.PullRequests.SingleAsync(p => p.Number == 1)).State);
    }

    [Fact]
    public async Task Stores_only_the_summary_of_a_pull_request_opened_and_closed_between_syncs()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        time.Now = Now.AddMinutes(15);
        gitHub.ClosedPullRequests = [Closed(7, closedAt: Now.AddMinutes(5), merged: false)];
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "closed"], gitHub.Calls); // no files, reviews or checks for closed pull requests
        await using var db = Db();
        var closed = await PullRequestsWithDetails(db).SingleAsync();
        Assert.Equal((7, PullRequestState.Closed, Now.AddMinutes(5)), (closed.Number, closed.State, closed.ClosedAt));
        Assert.Null(closed.MergedAt);
        Assert.Null(closed.DetailsSyncedAt);
        Assert.Null(closed.ChecksSyncedAt);
        Assert.Empty(closed.Files);
    }

    [Fact]
    public async Task The_first_sync_reads_the_whole_history_window_and_later_ones_only_since_the_last_sync()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        syncOptions.ClosedHistoryDays = 30;
        gitHub.ClosedPullRequests =
        [
            Closed(1, closedAt: Now.AddDays(-29), merged: true),
            Closed(2, closedAt: Now.AddDays(-40), merged: true, updatedAt: Now.AddDays(-40)),
        ];

        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        time.Now = Now.AddMinutes(15);
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal([Now.AddDays(-30), Now - PullRequestSyncService.ClosedListOverlap], gitHub.ClosedSince);
        await using var db = Db();
        Assert.Equal([1], await db.PullRequests.Select(p => p.Number).ToListAsync());
    }

    [Fact]
    public async Task Skips_a_closed_pull_request_that_closed_before_the_history_window_even_if_updated_since()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        syncOptions.ClosedHistoryDays = 30;
        gitHub.ClosedPullRequests = [Closed(3, closedAt: Now.AddDays(-100), merged: false, updatedAt: Now.AddHours(-1))];

        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        Assert.False(await db.PullRequests.AnyAsync());
    }

    [Fact]
    public async Task Deletes_closed_pull_requests_once_they_are_older_than_the_history_window()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        syncOptions.ClosedHistoryDays = 30;
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.ClosedPullRequests = [Closed(2, closedAt: Now.AddDays(-20), merged: true)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        time.Now = Now.AddDays(11); // pull request 2 closed 31 days ago now
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        Assert.Equal([1], await db.PullRequests.Select(p => p.Number).ToListAsync());
    }

    [Fact]
    public async Task A_reopened_pull_request_is_open_again_and_gets_its_details_fetched()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.ClosedPullRequests = [Closed(4, closedAt: Now.AddDays(-2), merged: false)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        time.Now = Now.AddMinutes(15);
        gitHub.ClosedPullRequests = [];
        gitHub.OpenPullRequests = [PullRequest(4, sha: "sha4", updatedAt: Now.AddMinutes(10))];
        gitHub.Files[4] = [File("b.cs", 2, 0)];
        gitHub.Calls.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(["pulls", "files:4", "reviews:4", "checks:sha4", "threads", "closed"], gitHub.Calls);
        await using var db = Db();
        var pr = await PullRequestsWithDetails(db).SingleAsync();
        Assert.Equal((PullRequestState.Open, (DateTimeOffset?)null), (pr.State, pr.ClosedAt));
        Assert.Equal(["b.cs"], pr.Files.Select(f => f.Path));
        Assert.Equal(Now.AddMinutes(15), pr.DetailsSyncedAt);
    }

    [Fact]
    public async Task Deletes_a_pull_request_that_is_neither_open_nor_in_the_closed_list()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1"), PullRequest(2, sha: "sha2")];
        gitHub.Files[2] = [File("a.cs", 1, 0)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(1, outcome!.Value.Result.Removed);
        await using var db = Db();
        Assert.Equal([1], await db.PullRequests.Select(p => p.Number).ToListAsync());
        Assert.Equal(0, await db.Set<PullRequestFile>().CountAsync()); // children are deleted with their pull request
    }

    [Fact]
    public async Task Syncs_a_repository_with_no_open_pull_requests()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(new RepoSyncResult(0, 0, 0, 0, Now), outcome!.Value.Result);
        await using var db = Db();
        Assert.Equal(Now, (await db.TrackedRepositories.SingleAsync()).LastSyncedAt);
    }

    [Fact]
    public async Task Returns_null_and_tracks_nothing_for_a_repository_the_user_cannot_see()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "secret", CancellationToken.None);

        Assert.Null(outcome);
        Assert.DoesNotContain("pulls", gitHub.Calls);
        await using var db = Db();
        Assert.False(await db.TrackedRepositories.AnyAsync());
    }

    [Fact]
    public async Task Users_tracking_the_same_repository_share_its_pull_requests()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        var bob = await AddUserAsync("bob", token: "token-bob");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];

        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        await CreateService().TrackAndSyncAsync(bob, "acme", "api", CancellationToken.None);
        await CreateService().TrackAndSyncAsync(bob, "acme", "api", CancellationToken.None);

        await using var db = Db();
        var tracked = await db.TrackedRepositories.Include(r => r.Users).SingleAsync();
        Assert.Equal([alice, bob], tracked.Users.Select(u => u.UserId).Order());
        Assert.Equal(1, await db.PullRequests.CountAsync());
    }

    [Fact]
    public async Task Keeps_progress_and_pauses_the_token_when_the_rate_limit_is_hit()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1"), PullRequest(2, sha: "sha2")];
        var resetsAt = Now.AddMinutes(20);
        gitHub.FailWith["files:2"] = new GitHubRateLimitException(resetsAt);

        var error = await Assert.ThrowsAsync<GitHubRateLimitException>(
            () => CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None));

        Assert.Equal(resetsAt, error.ResetsAt);
        Assert.Equal(resetsAt, rateLimits.BlockedUntil(alice));
        await using (var db = Db())
        {
            Assert.Equal([1], await db.PullRequests.Select(p => p.Number).ToListAsync());
            var tracked = await db.TrackedRepositories.SingleAsync();
            Assert.Null(tracked.LastSyncedAt);
            Assert.StartsWith("GitHub rate limit reached", tracked.LastSyncError);
            Assert.Equal(Now, tracked.LastSyncErrorAt);
        }

        // While paused, a manual sync is refused without calling GitHub.
        gitHub.Calls.Clear();
        await Assert.ThrowsAsync<GitHubRateLimitException>(
            () => CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None));
        Assert.Empty(gitHub.Calls);

        // After the reset, sync picks up where it stopped and clears the error.
        time.Now = resetsAt;
        gitHub.FailWith.Clear();
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        await using (var db = Db())
        {
            Assert.Equal([1, 2], await db.PullRequests.Select(p => p.Number).OrderBy(n => n).ToListAsync());
            Assert.Null((await db.TrackedRepositories.SingleAsync()).LastSyncError);
        }
    }

    [Fact]
    public async Task Records_an_error_and_rethrows_when_GitHub_is_unavailable()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.FailWith["pulls"] = new GitHubUnavailableException(new HttpRequestException("boom"));

        await Assert.ThrowsAsync<GitHubUnavailableException>(
            () => CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None));

        await using var db = Db();
        Assert.Equal("GitHub could not complete the request.", (await db.TrackedRepositories.SingleAsync()).LastSyncError);
        Assert.Null(rateLimits.BlockedUntil(alice));
    }

    [Fact]
    public async Task Background_sync_uses_the_most_recently_signed_in_user()
    {
        var alice = await AddUserAsync("alice", token: "token-alice", lastLoginAt: Now.AddDays(-2));
        var bob = await AddUserAsync("bob", token: "token-bob", lastLoginAt: Now.AddDays(-1));
        var trackedId = await TrackAsync(alice, bob);

        var result = await CreateService().SyncTrackedRepositoryAsync(trackedId, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(["token-bob"], gitHub.TokensUsed.Distinct());
    }

    [Fact]
    public async Task Background_sync_falls_back_to_another_user_when_a_token_is_rejected()
    {
        var alice = await AddUserAsync("alice", token: "token-alice", lastLoginAt: Now.AddDays(-2));
        var bob = await AddUserAsync("bob", token: "token-bob", lastLoginAt: Now.AddDays(-1));
        var trackedId = await TrackAsync(alice, bob);
        gitHub.RejectedTokens.Add("token-bob");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];

        var result = await CreateService().SyncTrackedRepositoryAsync(trackedId, CancellationToken.None);

        Assert.Equal(1, result!.OpenPullRequests);
        Assert.Equal(["token-bob", "token-alice"], gitHub.TokensUsed.Distinct());
        await using var db = Db();
        Assert.Null((await db.TrackedRepositories.SingleAsync()).LastSyncError);
    }

    [Fact]
    public async Task Background_sync_skips_rate_limited_users()
    {
        var alice = await AddUserAsync("alice", token: "token-alice", lastLoginAt: Now.AddDays(-2));
        var bob = await AddUserAsync("bob", token: "token-bob", lastLoginAt: Now.AddDays(-1));
        var trackedId = await TrackAsync(alice, bob);
        rateLimits.Block(bob, Now.AddMinutes(30));

        await CreateService().SyncTrackedRepositoryAsync(trackedId, CancellationToken.None);

        Assert.Equal(["token-alice"], gitHub.TokensUsed.Distinct());
    }

    [Fact]
    public async Task Background_sync_records_an_error_when_no_user_has_a_working_token()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        var carol = await AddUserAsync("carol", token: null);
        var trackedId = await TrackAsync(alice, carol);
        gitHub.RejectedTokens.Add("token-alice");

        var result = await CreateService().SyncTrackedRepositoryAsync(trackedId, CancellationToken.None);

        Assert.Null(result);
        await using var db = Db();
        Assert.StartsWith("No user tracking this repository", (await db.TrackedRepositories.SingleAsync()).LastSyncError);
    }

    [Fact]
    public async Task Background_sync_removes_a_user_who_lost_access_and_uses_the_next_one()
    {
        var alice = await AddUserAsync("alice", token: "token-alice", lastLoginAt: Now.AddDays(-2));
        var bob = await AddUserAsync("bob", token: "token-bob", lastLoginAt: Now.AddDays(-1));
        var trackedId = await TrackAsync(alice, bob);
        gitHub.HiddenFromTokens.Add("token-bob");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];

        var result = await CreateService().SyncTrackedRepositoryAsync(trackedId, CancellationToken.None);

        Assert.Equal(1, result!.OpenPullRequests);
        await using var db = Db();
        var tracked = await db.TrackedRepositories.Include(r => r.Users).SingleAsync();
        Assert.Equal([alice], tracked.Users.Select(u => u.UserId));
        Assert.Null(tracked.LastSyncError);
    }

    [Fact]
    public async Task A_manual_sync_by_a_user_who_lost_access_removes_their_link_and_reports_not_found()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        gitHub.HiddenFromTokens.Add("token-alice"); // the repository list is still cached for two minutes

        await Assert.ThrowsAsync<GitHubNotFoundException>(
            () => CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None));

        await using var db = Db();
        Assert.False(await db.TrackedRepositoryUsers.AnyAsync());
    }

    [Fact]
    public async Task Skips_a_single_pull_request_that_returns_not_found()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1"), PullRequest(2, sha: "sha2")];
        gitHub.FailWith["files:1"] = new GitHubNotFoundException();

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.NotNull(outcome);
        await using var db = Db();
        Assert.Equal([2], await db.PullRequests.Select(p => p.Number).ToListAsync());
        Assert.True(await db.TrackedRepositoryUsers.AnyAsync(t => t.UserId == alice));
        Assert.Null((await db.TrackedRepositories.SingleAsync()).LastSyncError);
    }

    [Fact]
    public async Task Background_sync_returns_null_for_an_unknown_repository()
    {
        Assert.Null(await CreateService().SyncTrackedRepositoryAsync(12345, CancellationToken.None));
        Assert.Empty(gitHub.Calls);
    }

    [Fact]
    public async Task Updates_unresolved_threads_even_when_the_pull_request_did_not_change()
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.UnresolvedThreads[1] = 3;
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.UnresolvedThreads[1] = 0;
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        Assert.Equal(0, (await db.PullRequests.SingleAsync()).UnresolvedThreads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Keeps_the_thread_counts_and_finishes_when_only_counting_them_fails(bool notFound)
    {
        var alice = await AddUserAsync("alice", token: "token-alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1")];
        gitHub.UnresolvedThreads[1] = 3;
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.FailWith["threads"] = notFound
            ? new GitHubNotFoundException()
            : new GitHubUnavailableException(new HttpRequestException("boom"));
        time.Now = Now.AddMinutes(15);
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        Assert.Equal(3, (await db.PullRequests.SingleAsync()).UnresolvedThreads);
        Assert.True(await db.TrackedRepositoryUsers.AnyAsync()); // a 404 here is not lost access
        var tracked = await db.TrackedRepositories.SingleAsync();
        Assert.Equal(Now.AddMinutes(15), tracked.LastSyncedAt);
        Assert.Null(tracked.LastSyncError);
    }

    [Fact]
    public async Task A_reviewer_only_repository_stores_just_the_pull_requests_they_review()
    {
        var alice = await AddReviewerAsync("Alice");
        gitHub.OpenPullRequests =
        [
            PullRequest(1, sha: "sha1", requestedReviewers: ["alice"]),
            PullRequest(2, sha: "sha2"),
            PullRequest(3, sha: "sha3"),
        ];
        gitHub.ReviewedBy["Alice"] = [3];
        gitHub.ClosedPullRequests = [Closed(9, closedAt: Now.AddDays(-1), merged: true)];

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(2, outcome!.Value.Result.OpenPullRequests);
        Assert.DoesNotContain("files:2", gitHub.Calls);
        Assert.DoesNotContain("closed", gitHub.Calls);
        await using var db = Db();
        Assert.True((await db.TrackedRepositoryUsers.SingleAsync()).ReviewerOnly);
        Assert.Equal([1, 3], await db.PullRequests.Select(p => p.Number).OrderBy(n => n).ToListAsync());
    }

    [Fact]
    public async Task A_stored_pull_request_stays_open_when_the_reviewer_is_no_longer_asked()
    {
        var alice = await AddReviewerAsync("alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", requestedReviewers: ["alice"])];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", updatedAt: Now)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        var pr = await db.PullRequests.SingleAsync();
        Assert.Equal(PullRequestState.Open, pr.State);
        Assert.Empty(pr.RequestedReviewers); // updated, so it is no longer shown to them
    }

    [Fact]
    public async Task A_reviewers_pull_request_that_merges_is_kept_but_other_closed_ones_are_not_stored()
    {
        var alice = await AddReviewerAsync("alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", requestedReviewers: ["alice"])];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        gitHub.OpenPullRequests = [];
        gitHub.ClosedPullRequests = [Closed(1, closedAt: Now, merged: true), Closed(9, closedAt: Now, merged: true)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        await using var db = Db();
        var pr = await db.PullRequests.SingleAsync();
        Assert.Equal((1, PullRequestState.Merged), (pr.Number, pr.State));
    }

    [Fact]
    public async Task Everything_is_synced_once_a_member_tracks_a_reviewer_only_repository()
    {
        var alice = await AddReviewerAsync("alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", requestedReviewers: ["alice"]), PullRequest(2, sha: "sha2")];
        gitHub.ClosedPullRequests = [Closed(9, closedAt: Now.AddDays(-5), merged: true)];
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        var bob = await AddUserAsync("bob", token: "token-bob");
        gitHub.Repos.Add(Repo);
        await CreateService().TrackAndSyncAsync(bob, "acme", "api", CancellationToken.None);

        await using var db = Db();
        Assert.Equal([1, 2, 9], await db.PullRequests.Select(p => p.Number).OrderBy(n => n).ToListAsync());
        Assert.Equal(
            [(alice, true), (bob, false)],
            (await db.TrackedRepositoryUsers.OrderBy(t => t.UserId).ToListAsync()).Select(t => (t.UserId, t.ReviewerOnly)));
    }

    [Fact]
    public async Task A_failed_search_for_reviewed_pull_requests_does_not_stop_the_sync()
    {
        var alice = await AddReviewerAsync("alice");
        gitHub.OpenPullRequests = [PullRequest(1, sha: "sha1", requestedReviewers: ["alice"])];
        gitHub.FailWith["reviewed-by:alice"] = new GitHubUnavailableException(new HttpRequestException("boom"));

        var outcome = await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal(1, outcome!.Value.Result.OpenPullRequests);
    }

    [Fact]
    public async Task A_tracked_repository_still_syncs_after_it_drops_out_of_the_users_list()
    {
        var alice = await AddReviewerAsync("alice");
        await CreateService().TrackAndSyncAsync(alice, "acme", "api", CancellationToken.None);
        gitHub.ReviewingRepos.Clear();
        repoCache.Clear();

        var outcome = await CreateService().TrackAndSyncAsync(alice, "ACME", "api", CancellationToken.None);
        Assert.Equal("acme/api", outcome!.Value.FullName);

        // The link is the proof, so another user without one still gets nothing.
        var mallory = await AddUserAsync("mallory", token: "token-mallory");
        Assert.Null(await CreateService().TrackAndSyncAsync(mallory, "acme", "api", CancellationToken.None));
    }

    private PullRequestSyncService CreateService()
    {
        var db = Db();
        serviceContexts.Add(db);
        var repoService = new RepoService(gitHub, tokens, repoCache, NullLogger<RepoService>.Instance);
        return new PullRequestSyncService(
            db,
            gitHub,
            tokens,
            repoService,
            rateLimits,
            locks,
            time,
            Options.Create(syncOptions),
            NullLogger<PullRequestSyncService>.Instance);
    }

    private PrRadarDbContext Db() => PostgresFixture.CreateContext(connectionString);

    private static IQueryable<PullRequest> PullRequestsWithDetails(PrRadarDbContext db) =>
        db.PullRequests.Include(p => p.Files).Include(p => p.Reviews).Include(p => p.Checks).AsSplitQuery();

    /// <summary>Adds a user; with a null token, the user exists but their token cannot be used.</summary>
    private async Task<int> AddUserAsync(string login, string? token, DateTimeOffset? lastLoginAt = null)
    {
        await using var db = Db();
        var user = new User
        {
            GitHubId = Random.Shared.NextInt64(1, long.MaxValue),
            Login = login,
            EncryptedAccessToken = "not-used-by-these-tests",
            GrantedScopes = "repo",
            CreatedAt = Now,
            LastLoginAt = lastLoginAt ?? Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (token is not null)
        {
            tokens[user.Id] = token;
        }

        return user.Id;
    }

    /// <summary>A user who reviews in the repository but does not belong to it.</summary>
    private async Task<int> AddReviewerAsync(string login)
    {
        gitHub.Repos.Clear();
        gitHub.ReviewingRepos.Add(Repo);
        return await AddUserAsync(login, token: $"token-{login}");
    }

    private async Task<int> TrackAsync(params int[] userIds)
    {
        await using var db = Db();
        var tracked = new TrackedRepository
        {
            GitHubId = Repo.Id,
            Owner = Repo.Owner,
            Name = Repo.Name,
            DefaultBranch = Repo.DefaultBranch,
            HtmlUrl = Repo.HtmlUrl,
            CreatedAt = Now,
            Users = userIds.Select(id => new TrackedRepositoryUser { UserId = id, CreatedAt = Now }).ToList(),
        };
        db.TrackedRepositories.Add(tracked);
        await db.SaveChangesAsync();
        return tracked.Id;
    }

    private static GitHubPullRequest PullRequest(
        int number,
        string sha,
        DateTimeOffset? updatedAt = null,
        string? title = null,
        IReadOnlyList<string>? requestedReviewers = null,
        IReadOnlyList<string>? labels = null) =>
        new(
            Id: 10_000 + number,
            Number: number,
            Title: title ?? $"Pull request {number}",
            AuthorLogin: "author",
            AuthorAvatarUrl: null,
            IsDraft: false,
            HtmlUrl: $"https://github.com/acme/api/pull/{number}",
            BaseBranch: "main",
            HeadBranch: $"feature-{number}",
            HeadSha: sha,
            CreatedAt: Now.AddDays(-1),
            UpdatedAt: updatedAt ?? Now.AddHours(-1),
            RequestedReviewers: requestedReviewers ?? [],
            RequestedTeams: [],
            Labels: labels ?? []);

    private static GitHubPullRequest Closed(int number, DateTimeOffset closedAt, bool merged, DateTimeOffset? updatedAt = null) =>
        PullRequest(number, sha: $"sha{number}", updatedAt: updatedAt ?? closedAt) with
        {
            ClosedAt = closedAt,
            MergedAt = merged ? closedAt : null,
        };

    private static GitHubPullRequestFile File(string path, int additions, int deletions, string? previousPath = null) =>
        new(path, previousPath, previousPath is null ? "modified" : "renamed", additions, deletions);
}
