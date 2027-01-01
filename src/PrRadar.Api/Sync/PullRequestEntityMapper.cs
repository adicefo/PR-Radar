using PrRadar.Api.GitHub;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Sync;

/// <summary>Copies what GitHub returned onto the stored pull request rows.</summary>
internal static class PullRequestEntityMapper
{
    public static PullRequest CreatePullRequest(int trackedRepositoryId, GitHubPullRequest pr) => new()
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

    public static void ApplySummary(PullRequest entity, GitHubPullRequest pr)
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

    public static void ReplaceFiles(PullRequest entity, IReadOnlyList<GitHubPullRequestFile> files)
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

    public static void ReplaceReviews(PullRequest entity, IReadOnlyList<GitHubReview> reviews)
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

    public static void ReplaceChecks(PullRequest entity, IReadOnlyList<GitHubCheck> checks)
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
}
