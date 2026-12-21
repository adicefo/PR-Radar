using Microsoft.Extensions.Logging.Abstractions;
using PrRadar.Api.Pulls;
using PrRadar.Api.Repos;
using PrRadar.Api.Settings;
using PrRadar.Api.Sync;
using PrRadar.Core.Models;
using PrRadar.Core.Scoring;
using PrRadar.Data;
using PrRadar.Data.Entities;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;
using static PrRadar.Tests.Data.TestData;

namespace PrRadar.Tests.Pulls;

[Collection(PostgresCollection.Name)]
public sealed class PullRequestReadServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly List<PrRadarDbContext> contexts = [];
    private string connectionString = string.Empty;

    public async Task InitializeAsync() => connectionString = await postgres.CreateDatabaseAsync();

    public async Task DisposeAsync()
    {
        foreach (var context in contexts)
        {
            await context.DisposeAsync();
        }
    }

    [Fact]
    public async Task Lists_pull_requests_highest_score_first_with_their_reasons()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.AddRange(
            PullRequest(repo.Id, 1, files: [File("src/App.cs")], reviews: [Review("bob", ReviewState.Approved, Now)], checks: [Check("build", CheckOutcome.Passed)]),
            PullRequest(repo.Id, 2, ageDays: 20, files: [File("src/Migrations/0002.cs", 900, 100)], checks: [Check("build", CheckOutcome.Failed)]),
            PullRequest(repo.Id, 3, ageDays: 3, files: [File("src/Other.cs", 50)]));
        await db.SaveChangesAsync();

        var result = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("acme/api", result.Repo.FullName);
        Assert.Equal(3, result.Repo.OpenPullRequests);
        Assert.Equal(Now, result.ScoredAt);
        Assert.Equal([2, 3, 1], result.PullRequests.Select(p => p.Number));
        Assert.True(result.PullRequests[0].Score > result.PullRequests[1].Score);
        Assert.Equal(RiskLevel.High, result.PullRequests[0].RiskLevel);
        Assert.Equal(RiskLevel.Low, result.PullRequests[2].RiskLevel);
        Assert.All(result.PullRequests, p =>
        {
            Assert.Equal(Enum.GetValues<ScoringSignal>(), p.Signals.Select(s => s.Signal));
            Assert.All(p.Signals, s => Assert.False(string.IsNullOrWhiteSpace(s.Reason)));
            Assert.Equal(p.Signals.Sum(s => s.Points), p.Score);
        });
    }

    [Fact]
    public async Task Lists_only_open_pull_requests()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.AddRange(
            PullRequest(repo.Id, 1),
            Closed(PullRequest(repo.Id, 2, ageDays: 30), Now.AddDays(-1)),
            Closed(PullRequest(repo.Id, 3, ageDays: 30), Now.AddDays(-2), merged: false));
        await db.SaveChangesAsync();

        var result = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal([1], result!.PullRequests.Select(p => p.Number));
        Assert.Equal(1, result.Repo.OpenPullRequests);
    }

    [Fact]
    public async Task Detail_of_a_merged_pull_request_says_so()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        var pr = Closed(PullRequest(repo.Id, 2), Now.AddHours(-3));
        pr.DetailsSyncedAt = null;
        pr.ChecksSyncedAt = null;
        db.PullRequests.Add(pr);
        await db.SaveChangesAsync();

        var detail = await CreateService().GetAsync(alice, pr.Id, CancellationToken.None);

        Assert.NotNull(detail);
        Assert.Equal(
            (PullRequestState.Merged, Now.AddHours(-3), Now.AddHours(-3)),
            (detail.State, detail.ClosedAt, detail.MergedAt));
        Assert.Null(detail.DetailsSyncedAt);
        Assert.Null(detail.ChecksSyncedAt);
    }

    [Fact]
    public async Task Ties_are_listed_oldest_first()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.AddRange(PullRequest(repo.Id, 7), PullRequest(repo.Id, 5));
        await db.SaveChangesAsync();

        var result = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);

        Assert.Equal([5, 7], result!.PullRequests.Select(p => p.Number));
    }

    [Fact]
    public async Task Finds_the_repository_whatever_the_case_of_owner_and_name()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        await AddRepoAsync(db, "Acme", "Api", alice);

        var result = await CreateService().ListForRepoAsync(alice, "ACME", "api", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Acme/Api", result.Repo.FullName);
    }

    [Fact]
    public async Task Returns_null_for_a_repository_the_user_does_not_track()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var mallory = await AddUserAsync(db, "mallory");
        var repo = await AddRepoAsync(db, "acme", "secret", alice);
        db.PullRequests.Add(PullRequest(repo.Id, 1));
        await db.SaveChangesAsync();

        Assert.Null(await CreateService().ListForRepoAsync(mallory, "acme", "secret", CancellationToken.None));
        Assert.Null(await CreateService().ListForRepoAsync(alice, "acme", "unknown", CancellationToken.None));
    }

    [Fact]
    public async Task A_tracked_repository_without_open_pull_requests_gives_an_empty_list()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        await AddRepoAsync(db, "acme", "api", alice);

        var result = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Empty(result.PullRequests);
    }

    [Fact]
    public async Task Scores_with_the_users_own_settings()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var bob = await AddUserAsync(db, "bob");
        var repo = await AddRepoAsync(db, "acme", "api", alice, bob);
        db.PullRequests.Add(PullRequest(repo.Id, 1, files: [File("src/Migrations/0002.cs")]));
        await db.SaveChangesAsync();
        await Settings(Db()).SaveAsync(
            bob,
            ScoringOptions.Default with { Weights = new SignalWeights { RiskyFiles = 0 } },
            CancellationToken.None);

        var forAlice = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);
        var forBob = await CreateService().ListForRepoAsync(bob, "acme", "api", CancellationToken.None);

        var aliceRisky = forAlice!.PullRequests[0].Signals.Single(s => s.Signal == ScoringSignal.RiskyFiles);
        var bobRisky = forBob!.PullRequests[0].Signals.Single(s => s.Signal == ScoringSignal.RiskyFiles);
        Assert.Equal((13, 25), (aliceRisky.Points, aliceRisky.MaxPoints));
        Assert.Equal((0, 0), (bobRisky.Points, bobRisky.MaxPoints));
    }

    [Fact]
    public async Task Requested_teams_count_as_reviewers_and_are_named_with_the_owner()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.Add(PullRequest(repo.Id, 1, requestedReviewers: ["carol"], requestedTeams: ["backend"]));
        await db.SaveChangesAsync();

        var row = (await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None))!.PullRequests[0];

        Assert.Equal(["carol", "acme/backend"], row.RequestedReviewers);
        Assert.Equal(
            "Waiting on review from carol, acme/backend",
            row.Signals.Single(s => s.Signal == ScoringSignal.ReviewState).Reason);
    }

    [Fact]
    public async Task Detail_has_the_breakdown_flagged_files_review_timeline_and_checks()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        var pr = PullRequest(
            repo.Id,
            4,
            ageDays: 2,
            files: [File("src/Migrations/0002.cs", 40, 2), File("src/App.cs", 5, 1)],
            reviews: [Review("bob", ReviewState.Approved, Now.AddHours(-1)), Review("carol", ReviewState.ChangesRequested, Now.AddHours(-5))],
            checks: [Check("tests", CheckOutcome.Pending), Check("build", CheckOutcome.Failed)]);
        db.PullRequests.Add(pr);
        await db.SaveChangesAsync();

        var detail = await CreateService().GetAsync(alice, pr.Id, CancellationToken.None);

        Assert.NotNull(detail);
        Assert.Equal(("acme", "api", 4), (detail.RepoOwner, detail.RepoName, detail.Number));
        Assert.Equal(detail.Signals.Sum(s => s.Points), detail.Score);
        Assert.Equal(["src/Migrations/0002.cs"], detail.FlaggedFiles);
        Assert.Equal(
            [("src/App.cs", false), ("src/Migrations/0002.cs", true)],
            detail.Files.Select(f => (f.Path, f.IsRisky)));
        Assert.Equal(["carol", "bob"], detail.Reviews.Select(r => r.Reviewer));
        Assert.Equal(["build", "tests"], detail.Checks.Select(c => c.Name));
        Assert.Equal("Changes requested by carol", detail.Signals.Single(s => s.Signal == ScoringSignal.ReviewState).Reason);
        Assert.Equal("1 check failing: build", detail.Signals.Single(s => s.Signal == ScoringSignal.CiStatus).Reason);
    }

    [Fact]
    public async Task Detail_is_null_for_a_pull_request_in_a_repository_the_user_does_not_track()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var mallory = await AddUserAsync(db, "mallory");
        var repo = await AddRepoAsync(db, "acme", "secret", alice);
        var pr = PullRequest(repo.Id, 1);
        db.PullRequests.Add(pr);
        await db.SaveChangesAsync();

        Assert.Null(await CreateService().GetAsync(mallory, pr.Id, CancellationToken.None));
        Assert.Null(await CreateService().GetAsync(alice, pr.Id + 1000, CancellationToken.None));
        Assert.NotNull(await CreateService().GetAsync(alice, pr.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Lists_failed_checks_once_per_name_even_when_the_CI_weight_is_zero()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.Add(PullRequest(repo.Id, 1, checks:
        [
            Check("test", CheckOutcome.Failed, "Failed: 3 tests failed"),
            Check("build", CheckOutcome.Failed),
            Check("build", CheckOutcome.Failed, "Timed out"),
            Check("lint", CheckOutcome.Passed),
        ]));
        await db.SaveChangesAsync();
        await Settings(Db()).SaveAsync(
            alice,
            ScoringOptions.Default with { Weights = new SignalWeights { CiStatus = 0 } },
            CancellationToken.None);

        var row = (await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None))!.PullRequests[0];

        Assert.Equal(
            [new FailedCheckResponse("build", "Timed out", null), new FailedCheckResponse("test", "Failed: 3 tests failed", null)],
            row.FailedChecks);
        var detail = await CreateService().GetAsync(alice, row.Id, CancellationToken.None);
        Assert.Contains(detail!.Checks, c => c is { Name: "test", FailureReason: "Failed: 3 tests failed" });
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(2, 8)]
    public async Task Unresolved_threads_are_returned_and_scored(int? threads, int expectedPoints)
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        var pr = PullRequest(repo.Id, 1);
        pr.UnresolvedThreads = threads;
        db.PullRequests.Add(pr);
        await db.SaveChangesAsync();

        var row = (await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None))!.PullRequests[0];

        Assert.Equal(threads, row.UnresolvedThreads);
        Assert.Equal(expectedPoints, row.Signals.Single(s => s.Signal == ScoringSignal.UnresolvedComments).Points);
        Assert.Equal(threads, (await CreateService().GetAsync(alice, pr.Id, CancellationToken.None))!.UnresolvedThreads);
    }

    [Fact]
    public async Task A_reviewer_sees_only_the_pull_requests_they_review_and_a_member_sees_all()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "Alice");
        var bob = await AddUserAsync(db, "bob");
        var repo = await AddRepoAsync(db, "acme", "api", alice, bob);
        repo.Users.Single(u => u.UserId == alice).ReviewerOnly = true;
        var own = PullRequest(repo.Id, 4, reviews: [Review("alice", ReviewState.Commented, Now)]);
        own.AuthorLogin = "alice";
        var unrelated = PullRequest(repo.Id, 3, requestedReviewers: ["carol"]);
        var requested = PullRequest(repo.Id, 1, requestedReviewers: ["carol", "ALICE"]);
        db.PullRequests.AddRange(
            requested,
            PullRequest(repo.Id, 2, reviews: [Review("alice", ReviewState.Approved, Now)]),
            unrelated,
            own);
        await db.SaveChangesAsync();

        var forAlice = await CreateService().ListForRepoAsync(alice, "acme", "api", CancellationToken.None);
        var forBob = await CreateService().ListForRepoAsync(bob, "acme", "api", CancellationToken.None);

        Assert.Equal([1, 2], forAlice!.PullRequests.Select(p => p.Number).Order());
        Assert.Equal((2, true), (forAlice.Repo.OpenPullRequests, forAlice.Repo.ReviewerOnly));
        Assert.Equal([1, 2, 3, 4], forBob!.PullRequests.Select(p => p.Number).Order());
        Assert.Equal((4, false), (forBob.Repo.OpenPullRequests, forBob.Repo.ReviewerOnly));

        Assert.NotNull(await CreateService().GetAsync(alice, requested.Id, CancellationToken.None));
        Assert.Null(await CreateService().GetAsync(alice, unrelated.Id, CancellationToken.None));
        Assert.Null(await CreateService().GetAsync(alice, own.Id, CancellationToken.None));
        Assert.NotNull(await CreateService().GetAsync(bob, unrelated.Id, CancellationToken.None));
    }

    private PullRequestReadService CreateService()
    {
        var db = Db();
        return new PullRequestReadService(
            db,
            new TrackedRepoService(db, new RepositorySyncLocks()),
            Settings(db),
            new TestTimeProvider(Now));
    }

    private static ScoringSettingsService Settings(PrRadarDbContext db) =>
        new(db, new TestTimeProvider(Now), NullLogger<ScoringSettingsService>.Instance);

    private PrRadarDbContext Db()
    {
        var context = PostgresFixture.CreateContext(connectionString);
        contexts.Add(context);
        return context;
    }
}
