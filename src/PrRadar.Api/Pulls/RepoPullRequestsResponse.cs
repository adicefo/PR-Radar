using PrRadar.Api.Repos;

namespace PrRadar.Api.Pulls;

/// <summary>A tracked repository's open pull requests, highest score first.</summary>
/// <param name="ScoredAt">The moment staleness was measured from.</param>
public sealed record RepoPullRequestsResponse(
    TrackedRepoResponse Repo,
    DateTimeOffset ScoredAt,
    IReadOnlyList<PullRequestSummaryResponse> PullRequests);
