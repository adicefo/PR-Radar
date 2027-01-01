namespace PrRadar.Api.GuestDemo;

/// <summary>
/// Deletes expired guests on start-up and then every <see cref="Interval"/>. Runs even while the guest demo is turned
/// off, so guests from before it was turned off are still removed.
/// </summary>
public sealed class GuestCleanupWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<GuestCleanupWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            await CleanUpAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task CleanUpAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var guests = scope.ServiceProvider.GetRequiredService<GuestDemoService>();
            var deleted = await guests.DeleteExpiredAsync(cancellationToken);
            if (deleted > 0)
            {
                logger.LogInformation("Deleted {Count} expired guest demo users", deleted);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The database may be asleep or down; the next run tries again.
            logger.LogWarning(ex, "Could not delete expired guest demo users");
        }
    }
}
