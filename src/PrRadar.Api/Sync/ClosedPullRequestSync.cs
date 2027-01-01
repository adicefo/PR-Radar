using Microsoft.EntityFrameworkCore;
using PrRadar.Api.GitHub;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>The closed and merged half of a sync: what closed since the last sync, and the history window.</summary>
internal sealed class ClosedPullRequestSync(
    PrRadarDbContext db,
    IGitHubApi gitHub,
    TimeProvider timeProvider,
    ILogger logger)
{
    /// <summary>
    /// Marks pull requests that stopped being open as closed or merged, stores ones that opened and closed between
    /// syncs, and deletes closed ones older than the history window. Changes are saved by the caller.
    /// </summary>
    /// <param name="noLongerOpen">Stored as open, but missing from GitHub's open list. Emptied by this method.</param>
    /// <param name="onlyStored">Ignore closed pull requests that were never stored.</param>
    /// <returns>How many closed pull requests were stored or updated, and how many old ones were deleted.</returns>
    public async Task<(int ClosedStored, int Pruned)> SyncAsync(
        TrackedRepository tracked,
        string accessToken,
        Dictionary<int, PullRequest> noLongerOpen,
        List<int> openNumbers,
        DateTimeOffset historyStart,
        bool onlyStored,
        CancellationToken cancellationToken)
    {
        // Before anything closed is loaded, so the delete never removes a row this context is about to update.
        var pruned = await db.PullRequests
            .Where(p => p.TrackedRepositoryId == tracked.Id
                && p.State != PullRequestState.Open
                && p.ClosedAt < historyStart)
            .ExecuteDeleteAsync(cancellationToken);

        if (onlyStored && noLongerOpen.Count == 0)
        {
            return (0, pruned);
        }

        // The first sync reads the whole history window; later ones only what changed since the last sync.
        var since = tracked.LastSyncedAt is { } lastSynced && lastSynced - PullRequestSyncService.ClosedListOverlap > historyStart
            ? lastSynced - PullRequestSyncService.ClosedListOverlap
            : historyStart;
        var closed = (await gitHub.GetClosedPullRequestsAsync(
                accessToken, tracked.GitHubId, since, PullRequestSyncService.MaxClosedPages, cancellationToken))
            .Where(p => !openNumbers.Contains(p.Number) && (p.ClosedAt ?? since) >= historyStart)
            .DistinctBy(p => p.Number)
            .ToList();

        var closedNumbers = closed.Select(p => p.Number).ToList();
        var known = await db.PullRequests
            .Where(p => p.TrackedRepositoryId == tracked.Id
                && p.State != PullRequestState.Open
                && closedNumbers.Contains(p.Number))
            .ToDictionaryAsync(p => p.Number, cancellationToken);
        if (onlyStored)
        {
            closed.RemoveAll(p => !noLongerOpen.ContainsKey(p.Number) && !known.ContainsKey(p.Number));
        }

        foreach (var pr in closed)
        {
            // Closed since the last sync (its files, reviews and checks are kept), already stored as closed,
            // or never seen open: then only its summary is stored.
            if (!noLongerOpen.Remove(pr.Number, out var entity) && !known.TryGetValue(pr.Number, out entity))
            {
                entity = PullRequestEntityMapper.CreatePullRequest(tracked.Id, pr);
                db.PullRequests.Add(entity);
            }

            PullRequestEntityMapper.ApplySummary(entity, pr);
            if (entity.State == PullRequestState.Open)
            {
                // GitHub listed it as closed without a closing time; record it as closed now rather than open.
                entity.State = PullRequestState.Closed;
                entity.ClosedAt = timeProvider.GetUtcNow();
            }
        }

        if (noLongerOpen.Count > 0)
        {
            // Not open and not in the closed list: only possible after a very long gap between syncs, or if the
            // pull request was deleted. Its fate is unknown, so it is not kept as history.
            logger.LogInformation(
                "{Count} pull requests in repository {RepositoryId} are neither open nor recently closed; deleting them",
                noLongerOpen.Count,
                tracked.Id);
            db.PullRequests.RemoveRange(noLongerOpen.Values);
            noLongerOpen.Clear();
        }

        return (closed.Count, pruned);
    }
}
