using PrRadar.Core.Scoring;

namespace PrRadar.Api.Pulls;

/// <summary>One row of the ranked pull request list.</summary>
/// <param name="Id">PR Radar's id for the pull request, used by <c>GET /api/pulls/{id}</c>.</param>
/// <param name="RequestedReviewers">Users and teams (as <c>owner/team</c>) asked to review who have not yet.</param>
/// <param name="Signals">Every signal's points and reason, in a fixed order.</param>
/// <param name="FailedChecks">Failed CI checks, once per name. Does not depend on the CI weight.</param>
/// <param name="UnresolvedThreads">Unresolved review threads and open conversation comments; null when not counted yet.</param>
public sealed record PullRequestSummaryResponse(
    int Id,
    int Number,
    string Title,
    string Author,
    string? AuthorAvatarUrl,
    bool IsDraft,
    string HtmlUrl,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> RequestedReviewers,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Additions,
    int Deletions,
    int ChangedFiles,
    int Score,
    RiskLevel RiskLevel,
    IReadOnlyList<SignalResponse> Signals,
    IReadOnlyList<FailedCheckResponse> FailedChecks,
    int? UnresolvedThreads);
