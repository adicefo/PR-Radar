using PrRadar.Core.Scoring;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Pulls;

/// <summary>Everything the PR drawer shows: the score breakdown, flagged files, review timeline and checks.</summary>
/// <param name="State">Open, Closed or Merged. Only open pull requests appear in the ranked list.</param>
/// <param name="RequestedReviewers">Users and teams (as <c>owner/team</c>) asked to review who have not yet.</param>
/// <param name="FlaggedFiles">Paths that matched a risky-file pattern.</param>
/// <param name="Reviews">Submitted reviews, oldest first.</param>
/// <param name="UnresolvedThreads">Unresolved review threads and open conversation comments; null when not counted yet.</param>
/// <param name="DetailsSyncedAt">
/// When files and reviews were last fetched from GitHub; null for a pull request first seen after it closed.
/// </param>
/// <param name="ChecksSyncedAt">When checks were last fetched from GitHub; null if never.</param>
public sealed record PullRequestDetailResponse(
    int Id,
    string RepoOwner,
    string RepoName,
    int Number,
    string Title,
    string Author,
    string? AuthorAvatarUrl,
    bool IsDraft,
    PullRequestState State,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? MergedAt,
    string HtmlUrl,
    string BaseBranch,
    string HeadBranch,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> RequestedReviewers,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Additions,
    int Deletions,
    int ChangedFiles,
    int Score,
    RiskLevel RiskLevel,
    DateTimeOffset ScoredAt,
    IReadOnlyList<SignalResponse> Signals,
    IReadOnlyList<string> FlaggedFiles,
    IReadOnlyList<PullRequestFileResponse> Files,
    IReadOnlyList<PullRequestReviewResponse> Reviews,
    IReadOnlyList<PullRequestCheckResponse> Checks,
    int? UnresolvedThreads,
    DateTimeOffset? DetailsSyncedAt,
    DateTimeOffset? ChecksSyncedAt);
