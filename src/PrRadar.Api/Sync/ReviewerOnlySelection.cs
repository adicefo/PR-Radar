using Microsoft.EntityFrameworkCore;
using PrRadar.Api.GitHub;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>
/// Decides which pull requests to store for a repository that is tracked only by reviewers: a large public
/// repository can have thousands of open pull requests, and fetching their details would use up the rate limit for
/// nothing.
/// </summary>
internal sealed class ReviewerOnlySelection(PrRadarDbContext db, IGitHubApi gitHub, ILogger logger)
{
    /// <summary>
    /// The logins of the repository's users when all of them are only reviewers there; empty when at least one
    /// belongs to it, and so needs every pull request.
    /// </summary>
    public async Task<IReadOnlyList<string>> FindReviewerLoginsAsync(int trackedRepositoryId, CancellationToken cancellationToken)
    {
        var users = await db.TrackedRepositoryUsers
            .Where(t => t.TrackedRepositoryId == trackedRepositoryId)
            .Select(t => new { t.User.Login, t.ReviewerOnly })
            .ToListAsync(cancellationToken);
        return users.All(u => u.ReviewerOnly) ? users.Select(u => u.Login).ToList() : [];
    }

    /// <summary>
    /// The open pull requests the reviewers were asked to review or have reviewed, plus ones already stored.
    /// </summary>
    public async Task<IReadOnlyList<GitHubPullRequest>> FindPullRequestsToSyncAsync(
        TrackedRepository tracked,
        string accessToken,
        IReadOnlyList<GitHubPullRequest> open,
        IReadOnlyList<int> storedNumbers,
        IReadOnlyList<string> reviewerLogins,
        CancellationToken cancellationToken)
    {
        var wanted = storedNumbers.ToHashSet();
        foreach (var login in reviewerLogins)
        {
            wanted.UnionWith(open
                .Where(p => p.RequestedReviewers.Contains(login, StringComparer.OrdinalIgnoreCase))
                .Select(p => p.Number));
            try
            {
                wanted.UnionWith(await gitHub.GetOpenPullRequestsReviewedByAsync(
                    accessToken, tracked.Owner, tracked.Name, login, cancellationToken));
            }
            catch (Exception ex) when (ex is GitHubUnavailableException or GitHubNotFoundException)
            {
                // The open list just loaded, so this is about the search alone. The next sync tries again.
                logger.LogWarning(ex, "Could not search for reviewed pull requests in repository {RepositoryId}", tracked.Id);
            }
        }

        return open.Where(p => wanted.Contains(p.Number)).ToList();
    }
}
