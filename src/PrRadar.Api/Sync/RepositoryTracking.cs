using Microsoft.EntityFrameworkCore;
using PrRadar.Api.Repos;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>Finds and creates the links between users and the repositories they track.</summary>
internal sealed class RepositoryTracking(PrRadarDbContext db, TimeProvider timeProvider)
{
    public async Task<TrackedRepository?> FindTrackedAsync(
        int userId,
        string owner,
        string name,
        CancellationToken cancellationToken)
    {
        var ownerLower = owner.ToLowerInvariant();
        var nameLower = name.ToLowerInvariant();
        return await db.TrackedRepositories
            .Where(r => r.Users.Any(u => u.UserId == userId)
                && r.Owner.ToLower() == ownerLower
                && r.Name.ToLower() == nameLower)
            .OrderByDescending(r => r.LastSyncedAt != null)
            .ThenByDescending(r => r.LastSyncedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TrackedRepository> TrackAsync(int userId, RepoResponse repo, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tracked = await db.TrackedRepositories
            .Include(r => r.Users)
            .SingleOrDefaultAsync(r => r.GitHubId == repo.Id, cancellationToken);

        if (tracked is null)
        {
            tracked = new TrackedRepository
            {
                GitHubId = repo.Id,
                Owner = repo.Owner,
                Name = repo.Name,
                DefaultBranch = repo.DefaultBranch,
                HtmlUrl = repo.HtmlUrl,
                CreatedAt = now,
            };
            db.TrackedRepositories.Add(tracked);
        }

        // Keep the name current: repositories can be renamed or transferred.
        tracked.Owner = repo.Owner;
        tracked.Name = repo.Name;
        tracked.IsPrivate = repo.IsPrivate;
        tracked.DefaultBranch = repo.DefaultBranch;
        tracked.HtmlUrl = repo.HtmlUrl;

        var onlyReviewersBefore = tracked.Users.Count > 0 && tracked.Users.All(u => u.ReviewerOnly);
        var link = tracked.Users.SingleOrDefault(u => u.UserId == userId);
        if (link is null)
        {
            link = new TrackedRepositoryUser { UserId = userId, CreatedAt = now };
            tracked.Users.Add(link);
        }

        link.ReviewerOnly = !repo.IsMember;
        if (onlyReviewersBefore && repo.IsMember)
        {
            // Until now only some pull requests were stored. Start over, so this sync also reads the closed history.
            tracked.LastSyncedAt = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        return tracked;
    }
}
