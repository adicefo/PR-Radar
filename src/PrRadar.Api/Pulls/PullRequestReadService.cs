using Microsoft.EntityFrameworkCore;
using PrRadar.Api.Repos;
using PrRadar.Api.Settings;
using PrRadar.Core.Models;
using PrRadar.Core.Scoring;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Pulls;

/// <summary>
/// Reads synced pull requests from the database and scores them with the signed-in user's settings. Never calls
/// GitHub. A user only sees the pull requests <see cref="PullRequestVisibility"/> allows.
/// Scores are computed on every read, not stored, because staleness changes with time and settings with the user.
/// </summary>
public sealed class PullRequestReadService(
    PrRadarDbContext db,
    TrackedRepoService trackedRepos,
    ScoringSettingsService settings,
    TimeProvider timeProvider)
{
    /// <summary>
    /// The repository's open pull requests the user may see, highest score first (ties: oldest first). Null when the user does not
    /// track a repository with that owner and name.
    /// </summary>
    public async Task<RepoPullRequestsResponse?> ListForRepoAsync(
        int userId,
        string owner,
        string name,
        CancellationToken cancellationToken)
    {
        if (await trackedRepos.FindForUserAsync(userId, owner, name, cancellationToken) is not { } repo)
        {
            return null;
        }

        var pullRequests = await WithDetails()
            .Where(PullRequestVisibility.For(userId))
            .Where(p => p.TrackedRepositoryId == repo.Id && p.State == PullRequestState.Open)
            .ToListAsync(cancellationToken);

        var options = await settings.GetOptionsAsync(userId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var scores = PullRequestScorer.ScoreAll(
            pullRequests.Select(p => PullRequestSnapshotMapper.ToSnapshot(p, repo.Owner)).ToList(),
            options,
            now);

        var rows = pullRequests
            .Zip(scores, (pr, score) => ToSummary(pr, score, repo.Owner))
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.CreatedAt)
            .ThenBy(r => r.Number)
            .ToList();

        return new RepoPullRequestsResponse(repo, now, rows);
    }

    /// <summary>
    /// One pull request with its full score breakdown. Null when it does not exist or the user may not see
    /// it; the two cases look the same, so ids cannot be probed. Closed and merged pull requests
    /// are returned too (with their state), so a drawer opened just before a pull request closed still works.
    /// </summary>
    public async Task<PullRequestDetailResponse?> GetAsync(int userId, int id, CancellationToken cancellationToken)
    {
        var pr = await WithDetails()
            .Include(p => p.TrackedRepository)
            .Where(PullRequestVisibility.For(userId))
            .Where(p => p.Id == id)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (pr is null)
        {
            return null;
        }

        var options = await settings.GetOptionsAsync(userId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var owner = pr.TrackedRepository.Owner;
        var score = PullRequestScorer.Score(PullRequestSnapshotMapper.ToSnapshot(pr, owner), options, now);
        var flagged = score.FlaggedFiles.ToHashSet(StringComparer.Ordinal);

        return new PullRequestDetailResponse(
            pr.Id,
            owner,
            pr.TrackedRepository.Name,
            pr.Number,
            pr.Title,
            pr.AuthorLogin,
            pr.AuthorAvatarUrl,
            pr.IsDraft,
            pr.State,
            pr.ClosedAt,
            pr.MergedAt,
            pr.HtmlUrl,
            pr.BaseBranch,
            pr.HeadBranch,
            pr.Labels,
            PullRequestSnapshotMapper.RequestedReviewers(pr, owner),
            pr.CreatedAt,
            pr.UpdatedAt,
            pr.Additions,
            pr.Deletions,
            pr.ChangedFiles,
            score.Score,
            score.Level,
            now,
            ToSignals(score),
            score.FlaggedFiles,
            pr.Files
                .OrderBy(f => f.Path, StringComparer.Ordinal)
                .Select(f => new PullRequestFileResponse(
                    f.Path,
                    f.PreviousPath,
                    f.Status,
                    f.Additions,
                    f.Deletions,
                    flagged.Contains(f.Path)))
                .ToList(),
            pr.Reviews
                .OrderBy(r => r.SubmittedAt)
                .ThenBy(r => r.GitHubId)
                .Select(r => new PullRequestReviewResponse(r.ReviewerLogin, r.State, r.SubmittedAt))
                .ToList(),
            pr.Checks
                .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(c => new PullRequestCheckResponse(c.Name, c.Outcome, c.DetailsUrl, c.CompletedAt, c.FailureReason))
                .ToList(),
            pr.UnresolvedThreads,
            pr.DetailsSyncedAt,
            pr.ChecksSyncedAt);
    }

    private IQueryable<PullRequest> WithDetails() =>
        db.PullRequests
            .AsNoTracking()
            .Include(p => p.Files)
            .Include(p => p.Reviews)
            .Include(p => p.Checks)
            .AsSplitQuery();

    private static PullRequestSummaryResponse ToSummary(PullRequest pr, ScoreResult score, string repoOwner) => new(
        pr.Id,
        pr.Number,
        pr.Title,
        pr.AuthorLogin,
        pr.AuthorAvatarUrl,
        pr.IsDraft,
        pr.HtmlUrl,
        pr.Labels,
        PullRequestSnapshotMapper.RequestedReviewers(pr, repoOwner),
        pr.CreatedAt,
        pr.UpdatedAt,
        pr.Additions,
        pr.Deletions,
        pr.ChangedFiles,
        score.Score,
        score.Level,
        ToSignals(score),
        FailedChecks(pr),
        pr.UnresolvedThreads);

    private static List<FailedCheckResponse> FailedChecks(PullRequest pr) =>
        CheckRollup.WorstPerName(pr.Checks.Select(c => new CheckSnapshot(c.Name, c.Outcome)))
            .Where(c => c.Outcome == CheckOutcome.Failed)
            .Select(c =>
            {
                // Of two reports of the same check, prefer the one that says more.
                var check = pr.Checks
                    .Where(x => x.Name == c.Name && x.Outcome == CheckOutcome.Failed)
                    .OrderByDescending(x => x.FailureReason?.Length ?? 0)
                    .First();
                return new FailedCheckResponse(check.Name, check.FailureReason, check.DetailsUrl);
            })
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static List<SignalResponse> ToSignals(ScoreResult score) =>
        score.Signals.Select(s => new SignalResponse(s.Signal, s.Points, s.MaxPoints, s.Reason)).ToList();
}
