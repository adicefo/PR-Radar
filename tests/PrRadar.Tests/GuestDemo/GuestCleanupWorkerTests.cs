using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PrRadar.Api.GuestDemo;
using PrRadar.Tests.Api;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.GuestDemo;

[Collection(PostgresCollection.Name)]
public sealed class GuestCleanupWorkerTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Deletes_expired_guests_when_it_starts_and_leaves_everyone_else()
    {
        await using var api = new ApiFactory(postgres.NewDatabaseConnectionString());
        using var _ = api.CreateClient(); // starts the app, which migrates the database
        int expiredId, freshId, realId;
        await using (var db = api.CreateDbContext())
        {
            expiredId = await AddGuestAsync(db, DateTimeOffset.UtcNow.AddHours(-25));
            freshId = await AddGuestAsync(db, DateTimeOffset.UtcNow.AddHours(-1));
            realId = await TestData.AddUserAsync(db, "real-person");
        }

        using var worker = new GuestCleanupWorker(
            api.Services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<GuestCleanupWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(async () =>
            {
                await using var db = api.CreateDbContext();
                return !await db.Users.AnyAsync(u => u.Id == expiredId);
            });

            await using var check = api.CreateDbContext();
            Assert.Equal(
                new[] { freshId, realId }.Order(),
                (await check.Users.Select(u => u.Id).ToListAsync()).Order());
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task A_failing_cleanup_is_logged_and_does_not_stop_the_worker()
    {
        var services = new ServiceCollection()
            .AddScoped<GuestDemoService>(_ => throw new InvalidOperationException("The database is asleep."))
            .BuildServiceProvider();
        var logger = new RecordingLogger<GuestCleanupWorker>();
        using var worker = new GuestCleanupWorker(
            services.GetRequiredService<IServiceScopeFactory>(), new TestTimeProvider(DateTimeOffset.UtcNow), logger);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(() => Task.FromResult(logger.Warnings.Count > 0));

            Assert.Contains("Could not delete expired guest demo users", logger.Warnings[0]);
            Assert.False(worker.ExecuteTask!.IsCompleted, "The worker must keep running and try again next time.");
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<int> AddGuestAsync(PrRadar.Data.PrRadarDbContext db, DateTimeOffset createdAt)
    {
        var guest = new PrRadar.Data.Entities.User
        {
            GitHubId = -Random.Shared.NextInt64(1_000_000_000_000, long.MaxValue),
            Login = "demo-user",
            IsGuest = true,
            EncryptedAccessToken = "not-used",
            GrantedScopes = string.Empty,
            CreatedAt = createdAt,
            LastLoginAt = createdAt,
        };
        db.Users.Add(guest);
        await db.SaveChangesAsync();
        return guest.Id;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the cleanup worker.");
            await Task.Delay(50);
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                lock (Warnings)
                {
                    Warnings.Add(formatter(state, exception));
                }
            }
        }
    }
}
