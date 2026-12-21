using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Users;
using PrRadar.Core.Models;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>
/// Copies a repository's open pull requests, with their files, reviews and checks, from GitHub into the database.
/// Pull requests that close are kept, marked closed or merged, for <see cref="SyncOptions.ClosedHistoryDays"/>; so
/// are pull requests that were opened and closed between two syncs (their summary only), for insights.
/// <para>
/// To stay well inside GitHub's rate limit (Octokit cannot send ETags, so this does the same job):
/// <list type="bullet">
/// <item>Files are fetched again only when the head commit or base branch changed.</item>
/// <item>Reviews are fetched again only when updated_at changed.</item>
/// <item>Checks are fetched again when the head commit changed; while they are missing, running or failing, every
/// sync for a pull request active in the last day, and then at most every
/// <see cref="IdleChecksRecheckInterval"/> (missing checks: never, the repository probably has no CI).</item>
/// <item>Unresolved review threads are counted on every sync, in batches: resolving one may not change
/// updated_at.</item>
/// <item>When everyone tracking the repository is only a reviewer there, just the pull requests they review are
/// stored (see <see cref="FindPullRequestsToSyncAsync"/>).</item>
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
    IOptions<SyncOptions> options,
    ILogger<PullRequestSyncService> logger)
{
    /// <summary>A pull request updated more recently than this is "active": unsettled checks are fetched every sync.</summary>
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromDays(1);

    /// <summary>How often running or failing checks on an idle pull request are fetched again (re-runs, stuck checks).</summary>
    public static readonly TimeSpan IdleChecksRecheckInterval = TimeSpan.FromHours(6);

    /// <summary>
    /// Closed pull requests are listed from a little before the last sync, so a clock difference with GitHub never
    /// makes one slip through.
    /// </summary>
    public static readonly TimeSpan ClosedListOverlap = TimeSpan.FromHours(1);

    /// <summary>Most pages of 100 closed pull requests one sync reads, to cap the cost of a first sync.</summary>
    public const int MaxClosedPages = 20;

    /// <summary>
    /// Starts tracking the repository for the user and syncs it now. Returns null when the user cannot see a
    /// repository with that owner and name on GitHub.
    /// </summary>
    /// <exception cref="GitHubRateLimitException">The user's token is rate limited.</exception>
    /// <exception cref="GitHubUnauthorizedException">The user's token is missing or was rejected.</exception>
    /// <exception cref="GitHubUnavailableException">GitHub failed.</exception>
    public async Task<(string FullName, RepoSyncResult Result)?> TrackAndSyncAsync(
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

        var accessToken = await tokens.GetAccessTokenAsync(userId, cancellationToken)
            ?? throw new GitHubUnauthorizedException();

        // A repository the user already tracks can drop out of the list, for example when they only review there and
        // newer reviews pushed it out. The link proves they had access, and GitHub answers 404 if they lost it.
        var tracked = repo is not null
            ? await TrackAsync(userId, repo, cancellationToken)
            : await FindTrackedAsync(userId, owner, name, cancellationToken);
        if (tracked is null)
        {
            return null;
        }

        var result = await SyncAsync(tracked, userId, accessToken, cancellationToken);
        return ($"{tracked.Owner}/{tracked.Name}", result);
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

    private async Task<TrackedRepository?> FindTrackedAsync(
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

    private async Task<TrackedRepository> TrackAsync(int userId, RepoResponse repo, CancellationToken cancellationToken)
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
        var historyStart = now.AddDays(-options.Value.ClosedHistoryDays);
        var allOpen = await gitHub.GetOpenPullRequestsAsync(accessToken, tracked.GitHubId, cancellationToken);
        var openNumbers = allOpen.Select(p => p.Number).ToList();

        // Only pull requests stored as open, plus closed ones that are open again (reopened), need their details
        // compared; the closed history is never loaded whole.
        var stored = await WithDetails()
            .Where(p => p.TrackedRepositoryId == tracked.Id && p.State == PullRequestState.Open)
            .ToDictionaryAsync(p => p.Number, cancellationToken);
        var reopened = await WithDetails()
            .Where(p => p.TrackedRepositoryId == tracked.Id
                && p.State != PullRequestState.Open
                && openNumbers.Contains(p.Number))
            .ToDictionaryAsync(p => p.Number, cancellationToken);

        var reviewerLogins = await FindReviewerLoginsAsync(tracked.Id, cancellationToken);
        var reviewersOnly = reviewerLogins.Count > 0;
        var open = reviewersOnly
            ? await FindPullRequestsToSyncAsync(
                tracked, accessToken, allOpen, [.. stored.Keys, .. reopened.Keys], reviewerLogins, cancellationToken)
            : allOpen;

        var synced = new List<PullRequest>();
        var detailsRefreshed = 0;
        var checksRefreshed = 0;

        foreach (var pr in open)
        {
            if (!stored.Remove(pr.Number, out var entity))
            {
                reopened.Remove(pr.Number, out entity);
            }

            // Comments and labels bump updated_at but cannot change the files, so files wait for new code.
            // A pull request first stored after it closed has no details yet (DetailsSyncedAt is null).
            var needsFiles = entity?.DetailsSyncedAt is null || entity.HeadSha != pr.HeadSha || entity.BaseBranch != pr.BaseBranch;
            var needsReviews = entity?.DetailsSyncedAt is null || entity.UpdatedAt != pr.UpdatedAt;
            var needsChecks = entity?.ChecksSyncedAt is null || NeedsChecks(entity, entity.ChecksSyncedAt.Value, pr, now);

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
            synced.Add(entity);
        }

        await UpdateUnresolvedThreadsAsync(tracked, accessToken, synced, cancellationToken);

        // Whatever is left in `stored` was open at the last sync and is closed or merged now.
        var noLongerOpen = stored.Count;
        var (closedStored, pruned) = await SyncClosedPullRequestsAsync(
            tracked, accessToken, stored, openNumbers, historyStart, onlyStored: reviewersOnly, cancellationToken);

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
            "Synced repository {RepositoryId}: {OpenCount} open pull requests, {DetailsRefreshed} refreshed, {ChecksRefreshed} with new checks, {NoLongerOpen} no longer open, {ClosedStored} closed stored, {Pruned} old closed deleted",
            tracked.Id,
            open.Count,
            detailsRefreshed,
            checksRefreshed,
            noLongerOpen,
            closedStored,
            pruned);

        return new RepoSyncResult(open.Count, detailsRefreshed, checksRefreshed, noLongerOpen, now);
    }

    /// <summary>
    /// The logins of the repository's users when all of them are only reviewers there; empty when at least one
    /// belongs to it, and so needs every pull request.
    /// </summary>
    private async Task<IReadOnlyList<string>> FindReviewerLoginsAsync(int trackedRepositoryId, CancellationToken cancellationToken)
    {
        var users = await db.TrackedRepositoryUsers
            .Where(t => t.TrackedRepositoryId == trackedRepositoryId)
            .Select(t => new { t.User.Login, t.ReviewerOnly })
            .ToListAsync(cancellationToken);
        return users.All(u => u.ReviewerOnly) ? users.Select(u => u.Login).ToList() : [];
    }

    /// <summary>
    /// For a repository tracked only by reviewers: the open pull requests they were asked to review or have
    /// reviewed, plus ones already stored. A large public repository can have thousands of others, and fetching
    /// their details would use up the rate limit for nothing.
    /// </summary>
    private async Task<IReadOnlyList<GitHubPullRequest>> FindPullRequestsToSyncAsync(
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

    private async Task UpdateUnresolvedThreadsAsync(
        TrackedRepository tracked,
        string accessToken,
        List<PullRequest> pullRequests,
        CancellationToken cancellationToken)
    {
        if (pullRequests.Count == 0)
        {
            return;
        }

        try
        {
            var counts = await gitHub.GetUnresolvedThreadCountsAsync(
                accessToken,
                tracked.Owner,
                tracked.Name,
                pullRequests.Select(p => p.Number).ToList(),
                cancellationToken);
            foreach (var pullRequest in pullRequests)
            {
                if (counts.TryGetValue(pullRequest.Number, out var count))
                {
                    pullRequest.UnresolvedThreads = count;
                }
            }
        }
        catch (Exception ex) when (ex is GitHubUnavailableException or GitHubNotFoundException)
        {
            // Keep the previous counts. A 404 must not escape either: the pull requests just loaded, so it does not
            // mean the user lost access to the repository.
            logger.LogWarning(ex, "Could not count unresolved review threads in repository {RepositoryId}", tracked.Id);
        }
    }

    /// <summary>
    /// Marks pull requests that stopped being open as closed or merged, stores ones that opened and closed between
    /// syncs, and deletes closed ones older than the history window. Changes are saved by the caller.
    /// </summary>
    /// <param name="noLongerOpen">Stored as open, but missing from GitHub's open list. Emptied by this method.</param>
    /// <param name="onlyStored">Ignore closed pull requests that were never stored.</param>
    /// <returns>How many closed pull requests were stored or updated, and how many old ones were deleted.</returns>
    private async Task<(int ClosedStored, int Pruned)> SyncClosedPullRequestsAsync(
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
        var since = tracked.LastSyncedAt is { } lastSynced && lastSynced - ClosedListOverlap > historyStart
            ? lastSynced - ClosedListOverlap
            : historyStart;
        var closed = (await gitHub.GetClosedPullRequestsAsync(
                accessToken, tracked.GitHubId, since, MaxClosedPages, cancellationToken))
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
                entity = CreatePullRequest(tracked.Id, pr);
                db.PullRequests.Add(entity);
            }

            ApplySummary(entity, pr);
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

    private IQueryable<PullRequest> WithDetails() =>
        db.PullRequests
            .Include(p => p.Files)
            .Include(p => p.Reviews)
            .Include(p => p.Checks)
            .AsSplitQuery();

    private static bool NeedsChecks(PullRequest entity, DateTimeOffset checksSyncedAt, GitHubPullRequest pr, DateTimeOffset now)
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
        return active || now - checksSyncedAt >= IdleChecksRecheckInterval;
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
        entity.State = pr.MergedAt is not null ? PullRequestState.Merged
            : pr.ClosedAt is not null ? PullRequestState.Closed
            : PullRequestState.Open;
        entity.ClosedAt = pr.ClosedAt;
        entity.MergedAt = pr.MergedAt;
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
            FailureReason = c.FailureReason,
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
