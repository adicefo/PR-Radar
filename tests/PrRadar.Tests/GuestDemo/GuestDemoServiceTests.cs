using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Api.GitHub.Demo;
using PrRadar.Api.GuestDemo;
using PrRadar.Api.Repos;
using PrRadar.Api.Sync;
using PrRadar.Api.Users;
using PrRadar.Data;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.GuestDemo;

/// <summary>
/// Runs guests through the real chain: encrypted guest token, <see cref="GuestDemoGitHubApi"/>, demo data and the
/// real sync, with a fake GitHub that must never be called.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class GuestDemoServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    private readonly TestTimeProvider time = new(Start);
    private readonly FakeGitHubApi gitHub = new();
    private readonly MemoryCache repoCache = new(new MemoryCacheOptions());
    private readonly GitHubTokenProtector protector =
        new(new EphemeralDataProtectionProvider(), NullLogger<GitHubTokenProtector>.Instance);
    private readonly List<PrRadarDbContext> serviceContexts = [];
    private DemoGitHubApi demo = null!;
    private string connectionString = string.Empty;

    public async Task InitializeAsync()
    {
        connectionString = await postgres.CreateDatabaseAsync();
        demo = new DemoGitHubApi(time);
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
    public async Task A_new_guest_tracks_the_demo_repositories_without_any_call_to_GitHub()
    {
        var session = await CreateService().StartAsync(CancellationToken.None);

        Assert.Equal(Start + TimeSpan.FromHours(24), session.ExpiresAt);
        await using var db = Db();
        var guest = await db.Users.SingleAsync(u => u.Id == session.UserId);
        Assert.True(guest.IsGuest);
        Assert.True(guest.GitHubId < 0);
        Assert.Equal(DemoGitHubScenario.Login, guest.Login);
        Assert.Equal(
            ["acme/mobile-app", "acme/platform", "demo-user/payments-api", "demo-user/web-dashboard"],
            await db.TrackedRepositoryUsers
                .Where(t => t.UserId == session.UserId)
                .Select(t => t.TrackedRepository.Owner + "/" + t.TrackedRepository.Name)
                .OrderBy(n => n)
                .ToListAsync());
        Assert.NotEmpty(await db.PullRequests.ToListAsync());
        Assert.Empty(gitHub.Calls);
    }

    [Fact]
    public async Task Each_guest_is_a_separate_user_sharing_the_demo_repositories()
    {
        var first = await CreateService().StartAsync(CancellationToken.None);
        var second = await CreateService().StartAsync(CancellationToken.None);

        Assert.NotEqual(first.UserId, second.UserId);
        await using var db = Db();
        Assert.Equal(4, await db.TrackedRepositories.CountAsync());
        Assert.Equal(8, await db.TrackedRepositoryUsers.CountAsync());
    }

    [Fact]
    public async Task Ending_a_session_deletes_the_guest_and_their_links_but_never_a_real_user()
    {
        var session = await CreateService().StartAsync(CancellationToken.None);
        int realUserId;
        await using (var db = Db())
        {
            realUserId = await TestData.AddUserAsync(db, "real-person");
        }

        await CreateService().EndAsync(session.UserId, CancellationToken.None);
        await CreateService().EndAsync(realUserId, CancellationToken.None);

        await using var check = Db();
        Assert.Equal([realUserId], await check.Users.Select(u => u.Id).ToListAsync());
        Assert.Empty(await check.TrackedRepositoryUsers.ToListAsync());
        Assert.Equal(4, await check.TrackedRepositories.CountAsync());
    }

    [Fact]
    public async Task Only_guests_whose_session_has_ended_are_deleted()
    {
        var expired = await CreateService().StartAsync(CancellationToken.None);
        int realUserId;
        await using (var db = Db())
        {
            realUserId = await TestData.AddUserAsync(db, "real-person");
        }

        time.Now = Start + TimeSpan.FromHours(23);
        var current = await CreateService().StartAsync(CancellationToken.None);

        time.Now = Start + TimeSpan.FromHours(24);
        var deleted = await CreateService().DeleteExpiredAsync(CancellationToken.None);

        Assert.Equal(1, deleted);
        await using var check = Db();
        Assert.Equal(
            new[] { realUserId, current.UserId }.Order(),
            (await check.Users.Select(u => u.Id).ToListAsync()).Order());
        Assert.DoesNotContain(expired.UserId, await check.TrackedRepositoryUsers.Select(t => t.UserId).ToListAsync());
    }

    [Fact]
    public async Task Refuses_a_new_guest_when_the_cap_is_reached_and_accepts_one_again_after_a_guest_leaves()
    {
        var first = await CreateService(maxActiveGuests: 2).StartAsync(CancellationToken.None);
        await CreateService(maxActiveGuests: 2).StartAsync(CancellationToken.None);

        await Assert.ThrowsAsync<GuestDemoFullException>(() =>
            CreateService(maxActiveGuests: 2).StartAsync(CancellationToken.None));
        await using (var db = Db())
        {
            Assert.Equal(2, await db.Users.CountAsync(u => u.IsGuest));
        }

        await CreateService().EndAsync(first.UserId, CancellationToken.None);

        await CreateService(maxActiveGuests: 2).StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Real_users_do_not_count_towards_the_guest_cap()
    {
        await using (var db = Db())
        {
            await TestData.AddUserAsync(db, "real-person");
        }

        await CreateService(maxActiveGuests: 1).StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_failed_start_deletes_the_new_guest_so_it_does_not_count_towards_the_cap()
    {
        // Rate limit the ids the new guest can get, so tracking the demo repositories throws after the guest was saved.
        var gate = new GitHubRateLimitGate(time);
        for (var id = 1; id <= 10; id++)
        {
            gate.Block(id, Start.AddHours(1));
        }

        await Assert.ThrowsAsync<GitHubRateLimitException>(() =>
            CreateService(gate: gate).StartAsync(CancellationToken.None));

        await using var db = Db();
        Assert.Equal(0, await db.Users.CountAsync(u => u.IsGuest));
    }

    private GuestDemoService CreateService(int maxActiveGuests = 200, GitHubRateLimitGate? gate = null)
    {
        var db = Db();
        serviceContexts.Add(db);
        var router = new GuestDemoGitHubApi(gitHub, demo);
        var tokens = new UserAccountService(db, protector, time);
        var sync = new PullRequestSyncService(
            db,
            router,
            tokens,
            new RepoService(router, tokens, repoCache, NullLogger<RepoService>.Instance),
            gate ?? new GitHubRateLimitGate(time),
            new RepositorySyncLocks(),
            time,
            Options.Create(new SyncOptions()),
            NullLogger<PullRequestSyncService>.Instance);
        return new GuestDemoService(
            db,
            protector,
            sync,
            demo,
            time,
            Options.Create(new GuestDemoOptions { Enabled = true, MaxActiveGuests = maxActiveGuests }),
            NullLogger<GuestDemoService>.Instance);
    }

    private PrRadarDbContext Db() => PostgresFixture.CreateContext(connectionString);
}
