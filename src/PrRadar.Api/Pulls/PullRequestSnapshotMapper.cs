using PrRadar.Core.Models;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Pulls;

/// <summary>Turns stored pull requests into what the scoring engine reads. Files, reviews and checks must be loaded.</summary>
public static class PullRequestSnapshotMapper
{
    public static PullRequestSnapshot ToSnapshot(PullRequest pullRequest, string repoOwner) => new()
    {
        Number = pullRequest.Number,
        Author = pullRequest.AuthorLogin,
        IsDraft = pullRequest.IsDraft,
        CreatedAt = pullRequest.CreatedAt,
        UpdatedAt = pullRequest.UpdatedAt,
        Files = pullRequest.Files.Select(f => new FileChange(f.Path, f.Additions, f.Deletions)).ToList(),
        RequestedReviewers = RequestedReviewers(pullRequest, repoOwner),
        Reviews = pullRequest.Reviews.Select(r => new ReviewSnapshot(r.ReviewerLogin, r.State, r.SubmittedAt)).ToList(),
        Checks = pullRequest.Checks.Select(c => new CheckSnapshot(c.Name, c.Outcome)).ToList(),
        UnresolvedThreads = pullRequest.UnresolvedThreads,
    };

    /// <summary>
    /// Requested users, then requested teams written as <c>owner/team</c> the way GitHub shows them. A requested
    /// team counts as a reviewer: the pull request is not waiting for someone to be assigned.
    /// </summary>
    public static IReadOnlyList<string> RequestedReviewers(PullRequest pullRequest, string repoOwner) =>
        [.. pullRequest.RequestedReviewers, .. pullRequest.RequestedTeams.Select(team => $"{repoOwner}/{team}")];
}
