using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Data;

namespace PrRadar.Api.Sync;

/// <summary>Syncs every tracked repository on start-up and then every <see cref="SyncOptions.IntervalMinutes"/>.</summary>
public sealed class PullRequestSyncWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<SyncOptions> options,
    TimeProvider timeProvider,
    ILogger<PullRequestSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Background pull request sync is disabled");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(settings.IntervalMinutes), timeProvider);
        do
        {
            await SyncAllAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>One pass over every tracked repository. A failure in one repository never stops the others.</summary>
    public async Task SyncAllAsync(CancellationToken cancellationToken)
    {
        List<int> repositoryIds;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PrRadarDbContext>();

            // Least recently synced first, so a rate limit part way through never starves the same repositories.
            repositoryIds = await db.TrackedRepositories
                .Where(r => r.Users.Any())
                .OrderBy(r => r.LastSyncedAt.HasValue)
                .ThenBy(r => r.LastSyncedAt)
                .Select(r => r.Id)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not load the tracked repositories to sync");
            return;
        }

        foreach (var repositoryId in repositoryIds)
        {
            try
            {
                // A fresh scope per repository keeps each DbContext small and independent.
                await using var scope = scopeFactory.CreateAsyncScope();
                var sync = scope.ServiceProvider.GetRequiredService<PullRequestSyncService>();
                await sync.SyncTrackedRepositoryAsync(repositoryId, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (GitHubRateLimitException)
            {
                // Already logged and recorded by the sync service; the rate limit gate skips this token for now.
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Background sync failed for repository {RepositoryId}", repositoryId);
            }
        }
    }
}
