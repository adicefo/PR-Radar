using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PrRadar.Api.Pulls;
using PrRadar.Api.Sync;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Repos;

/// <summary>
/// The repositories a user tracks, read from the database. A user only ever sees repositories they are linked to
/// in <c>TrackedRepositoryUsers</c>: that link is what proves they can see the repository on GitHub.
/// </summary>
public sealed class TrackedRepoService(PrRadarDbContext db, RepositorySyncLocks locks)
{
    public async Task<IReadOnlyList<TrackedRepoResponse>> ListForUserAsync(int userId, CancellationToken cancellationToken) =>
        await TrackedBy(userId)
            .OrderBy(r => r.Owner)
            .ThenBy(r => r.Name)
            .Select(ToResponse(userId))
            .ToListAsync(cancellationToken);

    /// <summary>The tracked repository with this owner and name (any case), or null when the user does not track it.</summary>
    public async Task<TrackedRepoResponse?> FindForUserAsync(
        int userId,
        string owner,
        string name,
        CancellationToken cancellationToken)
    {
        var ownerLower = owner.ToLowerInvariant();
        var nameLower = name.ToLowerInvariant();

        return await TrackedBy(userId)
            .Where(r => r.Owner.ToLower() == ownerLower && r.Name.ToLower() == nameLower)
            // After a rename, a stale row can briefly share the name; the most recently synced one is current.
            // (PostgreSQL sorts nulls first when descending, hence the explicit null check.)
            .OrderByDescending(r => r.LastSyncedAt != null)
            .ThenByDescending(r => r.LastSyncedAt)
            .Select(ToResponse(userId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Stops tracking the repository for the user. When nobody tracks it any more, the repository and its pull
    /// requests are deleted too, since no token is left to sync it with. Returns false when the user did not track it.
    /// </summary>
    public async Task<bool> UntrackAsync(int userId, string owner, string name, CancellationToken cancellationToken)
    {
        if (await FindForUserAsync(userId, owner, name, cancellationToken) is not { } repo)
        {
            return false;
        }

        // Wait for a running sync of this repository, so it never writes to rows being deleted.
        using var _ = await locks.AcquireAsync(repo.Id, cancellationToken);

        await db.TrackedRepositoryUsers
            .Where(t => t.TrackedRepositoryId == repo.Id && t.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        // One statement, so a user who starts tracking it at the same moment is never left without the repository.
        await db.TrackedRepositories
            .Where(r => r.Id == repo.Id && !r.Users.Any())
            .ExecuteDeleteAsync(cancellationToken);

        return true;
    }

    private static Expression<Func<TrackedRepository, TrackedRepoResponse>> ToResponse(int userId)
    {
        var visible = PullRequestVisibility.For(userId);
        return r => new TrackedRepoResponse(
            r.Id,
            r.Owner,
            r.Name,
            r.Owner + "/" + r.Name,
            r.IsPrivate,
            r.HtmlUrl,
            r.PullRequests.AsQueryable().Where(visible).Count(p => p.State == PullRequestState.Open),
            r.LastSyncedAt,
            r.LastSyncError,
            r.LastSyncErrorAt,
            r.Users.Any(u => u.UserId == userId && u.ReviewerOnly));
    }

    private IQueryable<TrackedRepository> TrackedBy(int userId) =>
        db.TrackedRepositories.AsNoTracking().Where(r => r.Users.Any(u => u.UserId == userId));
}
