using Microsoft.EntityFrameworkCore;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Users;
using PrRadar.Core.Models;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>
/// Copies a repository's open pull requests, with their files, reviews and checks, from GitHub into the database.
/// <para>
/// To stay well inside GitHub's rate limit (Octokit cannot send ETags, so this does the same job):
/// <list type="bullet">
/// <item>Files are fetched again only when the head commit or base branch changed.</item>
/// <item>Reviews are fetched again only when updated_at changed.</item>
/// <item>Checks are fetched again when the head commit changed; while they are missing, running or failing, every
/// sync for a pull request active in the last day, and then at most every
/// <see cref="IdleChecksRecheckInterval"/> (missing checks: never, the repository probably has no CI).</item>
/// </list>
/// </para>
/// <para>
/// A 404 on the repository means the token's user can no longer see it, so their tracking link is removed: they
/// stop being used for sync and lose access to its pull requests here too.
/// </para>
/// </summary>
public sealed class PullRequestSyncService(
    PrRadarDbContext db,
    IGitHubApi gitHub,
    IUserTokenStore tokens,
    RepoService repos,
    GitHubRateLimitGate rateLimits,
    RepositorySyncLocks locks,
    TimeProvider timeProvider,
    ILogger<PullRequestSyncService> logger)
{
    /// <summary>A pull request updated more recently than this is "active": unsettled checks are fetched every sync.</summary>
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromDays(1);

    /// <summary>How often running or failing checks on an idle pull request are fetched again (re-runs, stuck checks).</summary>
    public static readonly TimeSpan IdleChecksRecheckInterval = TimeSpan.FromHours(6);

    /// <summary>
    /// Starts tracking the repository for the user and syncs it now. Returns null when the user cannot see a
    /// repository with that owner and name on GitHub.
    /// </summary>
    /// <exception cref="GitHubRateLimitException">The user's token is rate limited.</exception>
    /// <exception cref="GitHubUnauthorizedException">The user's token is missing or was rejected.</exception>
    /// <exception cref="GitHubUnavailableException">GitHub failed.</exception>
    public async Task<(RepoResponse Repo, RepoSyncResult Result)?> TrackAndSyncAsync(
        int userId,
        string owner,
        string name,
        CancellationToken cancellationToken)
    {
        rateLimits.ThrowIfBlocked(userId);

        IReadOnlyList<RepoResponse> available;
        try
        {
            // The user's own repository list proves they can see this repository, so nobody can track (and then
            // read pull requests from) a private repository they have no access to.
            available = await repos.ListForUserAsync(userId, cancellationToken);
        }
        catch (GitHubRateLimitException ex)
        {
            rateLimits.Block(userId, ex.ResetsAt);
            throw;
        }

        var repo = available.FirstOrDefault(r =>
            string.Equals(r.Owner, owner, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (repo is null)
        {
            return null;
        }

        var accessToken = await tokens.GetAccessTokenAsync(userId, cancellationToken)
            ?? throw new GitHubUnauthorizedException();

        var tracked = await TrackAsync(userId, repo, cancellationToken);
        return (repo, await SyncAsync(tracked, userId, accessToken, cancellationToken));
    }

    /// <summary>
    /// Syncs a tracked repository with the token of one of the users tracking it, most recently signed in first,
    /// moving on to the next user if GitHub rejects a token. Returns null when no user's token could be used.
    /// </summary>
    /// <exception cref="GitHubRateLimitException">The token being used hit the rate limit.</exception>
    /// <exception cref="GitHubUnavailableException">GitHub failed.</exception>
    public async Task<RepoSyncResult?> SyncTrackedRepositoryAsync(int trackedRepositoryId, CancellationToken cancellationToken)
    {
        var tracked = await db.TrackedRepositories.SingleOrDefaultAsync(r => r.Id == trackedRepositoryId, cancellationToken);
        if (tracked is null)
        {
            return null;
        }

        var userIds = await db.TrackedRepositoryUsers
            .Where(t => t.TrackedRepositoryId == trackedRepositoryId)
            .OrderByDescending(t => t.User.LastLoginAt)
            .Select(t => t.UserId)
            .ToListAsync(cancellationToken);

        var anyRateLimited = false;
        foreach (var userId in userIds)
        {
            if (rateLimits.BlockedUntil(userId) is not null)
            {
                anyRateLimited = true;
                continue;
            }

            var accessToken = await tokens.GetAccessTokenAsync(userId, cancellationToken);
            if (accessToken is null)
            {
                continue;
            }

            try
            {
                return await SyncAsync(tracked, userId, accessToken, cancellationToken);
            }
            catch (GitHubUnauthorizedException)
            {
                logger.LogInformation(
                    "GitHub rejected the token of user {UserId} while syncing repository {RepositoryId}; trying the next user",
                    userId,
                    trackedRepositoryId);
            }
            catch (GitHubNotFoundException)
            {
                // SyncAsync already removed this user's link; someone else may still have access.
            }
        }

        if (anyRateLimited)
        {
            logger.LogDebug("Skipping repository {RepositoryId}: its users' tokens are rate limited", trackedRepositoryId);
        }
        else
        {
            await RecordFailureAsync(
                tracked.Id,
                "No user tracking this repository has a working GitHub sign-in. Sign in again to resume syncing.",
                cancellationToken);
        }

        return null;
    }

    private async Task<TrackedRepository> TrackAsync(int userId, RepoResponse repo, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tracked = await db.TrackedRepositories
            .Include(r => r.Users.Where(u => u.UserId == userId))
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

        if (tracked.Users.Count == 0)
        {
            tracked.Users.Add(new TrackedRepositoryUser { UserId = userId, CreatedAt = now });
        }

        await db.SaveChangesAsync(cancellationToken);
        return tracked;
    }

    private async Task<RepoSyncResult> SyncAsync(
        TrackedRepository tracked,
        int userId,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var _ = await locks.AcquireAsync(tracked.Id, cancellationToken);

        try
        {
            return await SyncPullRequestsAsync(tracked, accessToken, cancellationToken);
        }
        catch (GitHubRateLimitException ex)
        {
            var until = rateLimits.Block(userId, ex.ResetsAt);
            logger.LogWarning(
                "GitHub rate limit reached while syncing repository {RepositoryId}; user {UserId} is paused until {ResetsAt}",
                tracked.Id,
                userId,
                until);
            await RecordFailureAsync(tracked.Id, $"GitHub rate limit reached. Sync resumes after {until:u}.", cancellationToken);
            throw;
        }
        catch (GitHubUnauthorizedException)
        {
            await RecordFailureAsync(tracked.Id, "GitHub rejected the access token.", cancellationToken);
            throw;
        }
        catch (GitHubNotFoundException)
        {
            logger.LogInformation(
                "Repository {RepositoryId} is not visible to user {UserId} any more; removing their tracking link",
                tracked.Id,
                userId);
            await db.TrackedRepositoryUsers
                .Where(t => t.TrackedRepositoryId == tracked.Id && t.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);
            await RecordFailureAsync(
                tracked.Id,
                "GitHub could not find the repository with one user's sign-in; that user was removed from it.",
                cancellationToken);
            throw;
        }
        catch (GitHubUnavailableException)
        {
            await RecordFailureAsync(tracked.Id, "GitHub could not complete the request.", cancellationToken);
            throw;
        }
    }

    private async Task<RepoSyncResult> SyncPullRequestsAsync(
        TrackedRepository tracked,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var open = await gitHub.GetOpenPullRequestsAsync(accessToken, tracked.GitHubId, cancellationToken);

        var stored = await db.PullRequests
            .Where(p => p.TrackedRepositoryId == tracked.Id)
            .Include(p => p.Files)
            .Include(p => p.Reviews)
            .Include(p => p.Checks)
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Number, cancellationToken);

        var detailsRefreshed = 0;
        var checksRefreshed = 0;

        foreach (var pr in open)
        {
            stored.Remove(pr.Number, out var entity);

            // Comments and labels bump updated_at but cannot change the files, so files wait for new code.
            var needsFiles = entity is null || entity.HeadSha != pr.HeadSha || entity.BaseBranch != pr.BaseBranch;
            var needsReviews = entity is null || entity.UpdatedAt != pr.UpdatedAt;
            var needsChecks = entity is null || NeedsChecks(entity, pr, now);

            // Fetch everything before changing anything, so a GitHub failure never leaves a half-updated row.
            IReadOnlyList<GitHubPullRequestFile>? files;
            IReadOnlyList<GitHubReview>? reviews;
            IReadOnlyList<GitHubCheck>? checks;
            try
            {
                files = needsFiles
                    ? await gitHub.GetPullRequestFilesAsync(accessToken, tracked.GitHubId, pr.Number, cancellationToken)
                    : null;
                reviews = needsReviews
                    ? await gitHub.GetPullRequestReviewsAsync(accessToken, tracked.GitHubId, pr.Number, cancellationToken)
                    : null;
                checks = needsChecks
                    ? await gitHub.GetChecksAsync(accessToken, tracked.GitHubId, pr.HeadSha, cancellationToken)
                    : null;
            }
            catch (GitHubNotFoundException)
            {
                // The list just showed this pull request, so a 404 here is about it alone (for example its head
                // commit was garbage collected). Leave what is stored and try again next sync; a 404 must not
                // escape, or it would be read as the user losing access to the whole repository.
                logger.LogWarning(
                    "GitHub returned 404 for pull request {Number} in repository {RepositoryId}; skipping it this sync",
                    pr.Number,
                    tracked.Id);
                continue;
            }

            if (entity is null)
            {
                entity = CreatePullRequest(tracked.Id, pr);
                db.PullRequests.Add(entity);
            }

            ApplySummary(entity, pr);

            if (files is not null)
            {
                ReplaceFiles(entity, files);
            }

            if (reviews is not null)
            {
                ReplaceReviews(entity, reviews);
            }

            if (files is not null || reviews is not null)
            {
                entity.DetailsSyncedAt = now;
                detailsRefreshed++;
            }

            if (checks is not null)
            {
                ReplaceChecks(entity, checks);
                entity.ChecksSyncedAt = now;
                checksRefreshed++;
            }

            // Save each pull request on its own, so progress survives hitting the rate limit part way through.
            await db.SaveChangesAsync(cancellationToken);
        }

        // Whatever is left was merged or closed since the last sync.
        db.PullRequests.RemoveRange(stored.Values);
        tracked.LastSyncedAt = now;
        tracked.LastSyncError = null;
        tracked.LastSyncErrorAt = null;

        // A failure recorded earlier in this request (say, another user's rejected token) was written with
        // ExecuteUpdate, which the change tracker never saw. Force the clear, or the stale error would stay.
        var entry = db.Entry(tracked);
        entry.Property(r => r.LastSyncError).IsModified = true;
        entry.Property(r => r.LastSyncErrorAt).IsModified = true;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Synced repository {RepositoryId}: {OpenCount} open pull requests, {DetailsRefreshed} refreshed, {ChecksRefreshed} with new checks, {RemovedCount} removed",
            tracked.Id,
            open.Count,
            detailsRefreshed,
            checksRefreshed,
            stored.Count);

        return new RepoSyncResult(open.Count, detailsRefreshed, checksRefreshed, stored.Count, now);
    }

    private static bool NeedsChecks(PullRequest entity, GitHubPullRequest pr, DateTimeOffset now)
    {
        if (entity.HeadSha != pr.HeadSha)
        {
            return true;
        }

        var active = now - pr.UpdatedAt < ActiveWindow;

        if (entity.Checks.Count == 0)
        {
            // CI can take a while to report; after a quiet day without any check, assume there is no CI.
            return active;
        }

        // Passing (or skipped) checks on the same commit are final.
        if (entity.Checks.All(c => c.Outcome is CheckOutcome.Passed or CheckOutcome.Skipped))
        {
            return false;
        }

        // Running checks finish and failed ones get re-run, but neither changes updated_at. Follow them closely
        // while the pull request is active, then back off so stuck or permanently red checks cost little.
        return active || now - entity.ChecksSyncedAt >= IdleChecksRecheckInterval;
    }

    private static PullRequest CreatePullRequest(int trackedRepositoryId, GitHubPullRequest pr) => new()
    {
        TrackedRepositoryId = trackedRepositoryId,
        GitHubId = pr.Id,
        Number = pr.Number,
        Title = pr.Title,
        AuthorLogin = pr.AuthorLogin,
        HtmlUrl = pr.HtmlUrl,
        BaseBranch = pr.BaseBranch,
        HeadBranch = pr.HeadBranch,
        HeadSha = pr.HeadSha,
    };

    private static void ApplySummary(PullRequest entity, GitHubPullRequest pr)
    {
        entity.GitHubId = pr.Id;
        entity.Title = pr.Title;
        entity.AuthorLogin = pr.AuthorLogin;
        entity.AuthorAvatarUrl = pr.AuthorAvatarUrl;
        entity.IsDraft = pr.IsDraft;
        entity.HtmlUrl = pr.HtmlUrl;
        entity.BaseBranch = pr.BaseBranch;
        entity.HeadBranch = pr.HeadBranch;
        entity.HeadSha = pr.HeadSha;
        entity.CreatedAt = pr.CreatedAt;
        entity.UpdatedAt = pr.UpdatedAt;
        entity.RequestedReviewers = [.. pr.RequestedReviewers];
        entity.RequestedTeams = [.. pr.RequestedTeams];
        entity.Labels = [.. pr.Labels];
    }

    private static void ReplaceFiles(PullRequest entity, IReadOnlyList<GitHubPullRequestFile> files)
    {
        entity.Files.Clear();
        entity.Files.AddRange(files.Select(f => new PullRequestFile
        {
            Path = f.Path,
            PreviousPath = f.PreviousPath,
            Status = f.Status,
            Additions = f.Additions,
            Deletions = f.Deletions,
        }));

        entity.Additions = files.Sum(f => f.Additions);
        entity.Deletions = files.Sum(f => f.Deletions);
        entity.ChangedFiles = files.Count;
    }

    private static void ReplaceReviews(PullRequest entity, IReadOnlyList<GitHubReview> reviews)
    {
        entity.Reviews.Clear();
        entity.Reviews.AddRange(reviews.Select(r => new PullRequestReview
        {
            GitHubId = r.Id,
            ReviewerLogin = r.ReviewerLogin,
            State = r.State,
            SubmittedAt = r.SubmittedAt,
        }));
    }

    private static void ReplaceChecks(PullRequest entity, IReadOnlyList<GitHubCheck> checks)
    {
        entity.Checks.Clear();
        entity.Checks.AddRange(checks.Select(c => new PullRequestCheck
        {
            Name = c.Name,
            Outcome = c.Outcome,
            DetailsUrl = c.DetailsUrl,
            CompletedAt = c.CompletedAt,
        }));
    }

    /// <summary>Records why a sync failed, without touching anything else the context may be tracking.</summary>
    private async Task RecordFailureAsync(int trackedRepositoryId, string message, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await db.TrackedRepositories
            .Where(r => r.Id == trackedRepositoryId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.LastSyncError, message).SetProperty(r => r.LastSyncErrorAt, now),
                cancellationToken);
    }
}
