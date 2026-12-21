using Microsoft.EntityFrameworkCore;
using PrRadar.Api.Repos;
using PrRadar.Api.Sync;
using PrRadar.Data;
using PrRadar.Data.Entities;
using PrRadar.Tests.Data;
using static PrRadar.Tests.Data.TestData;

namespace PrRadar.Tests.Repos;

[Collection(PostgresCollection.Name)]
public sealed class TrackedRepoServiceTests(PostgresFixture postgres) : IAsyncLifetime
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
    public async Task Lists_only_the_users_own_repositories_with_their_sync_state()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var bob = await AddUserAsync(db, "bob");
        var web = await AddRepoAsync(db, "acme", "web", alice);
        var api = await AddRepoAsync(db, "acme", "api", alice, bob);
        await AddRepoAsync(db, "acme", "secret", bob);
        api.LastSyncError = "GitHub could not complete the request.";
        api.LastSyncErrorAt = Now;
        db.PullRequests.AddRange(PullRequest(api.Id, 1), PullRequest(api.Id, 2), PullRequest(web.Id, 1));
        await db.SaveChangesAsync();

        var repos = await Service().ListForUserAsync(alice, CancellationToken.None);

        Assert.Equal(["acme/api", "acme/web"], repos.Select(r => r.FullName));
        Assert.Equal(
            new TrackedRepoResponse(api.Id, "acme", "api", "acme/api", false, "https://github.com/acme/api", 2, Now,
                "GitHub could not complete the request.", Now, ReviewerOnly: false),
            repos[0]);
        Assert.Equal(1, repos[1].OpenPullRequests);
    }

    [Fact]
    public async Task Lists_nothing_for_a_user_who_tracks_nothing()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var bob = await AddUserAsync(db, "bob");
        await AddRepoAsync(db, "acme", "api", bob);

        Assert.Empty(await Service().ListForUserAsync(alice, CancellationToken.None));
    }

    [Fact]
    public async Task Untracking_keeps_the_repository_while_someone_else_tracks_it()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var bob = await AddUserAsync(db, "bob");
        var repo = await AddRepoAsync(db, "acme", "api", alice, bob);
        db.PullRequests.Add(PullRequest(repo.Id, 1));
        await db.SaveChangesAsync();

        Assert.True(await Service().UntrackAsync(alice, "ACME", "api", CancellationToken.None));

        var check = Db();
        Assert.Equal([bob], await check.TrackedRepositoryUsers.Select(t => t.UserId).ToListAsync());
        Assert.Equal(1, await check.PullRequests.CountAsync());
        Assert.Null(await Service().FindForUserAsync(alice, "acme", "api", CancellationToken.None));
    }

    [Fact]
    public async Task Untracking_by_the_last_user_deletes_the_repository_and_its_pull_requests()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var repo = await AddRepoAsync(db, "acme", "api", alice);
        db.PullRequests.Add(PullRequest(repo.Id, 1, files: [File("a.cs")]));
        await db.SaveChangesAsync();

        Assert.True(await Service().UntrackAsync(alice, "acme", "api", CancellationToken.None));

        var check = Db();
        Assert.False(await check.TrackedRepositories.AnyAsync());
        Assert.False(await check.PullRequests.AnyAsync());
        Assert.False(await check.Set<PullRequestFile>().AnyAsync());
    }

    [Fact]
    public async Task Untracking_a_repository_the_user_does_not_track_changes_nothing()
    {
        var db = Db();
        var alice = await AddUserAsync(db, "alice");
        var bob = await AddUserAsync(db, "bob");
        await AddRepoAsync(db, "acme", "api", bob);

        Assert.False(await Service().UntrackAsync(alice, "acme", "api", CancellationToken.None));
        Assert.Equal(1, await Db().TrackedRepositoryUsers.CountAsync());
    }

    private TrackedRepoService Service() => new(Db(), new RepositorySyncLocks());

    private PrRadarDbContext Db()
    {
        var context = PostgresFixture.CreateContext(connectionString);
        contexts.Add(context);
        return context;
    }
}
