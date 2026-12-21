using PrRadar.Core.Models;

namespace PrRadar.Api.Pulls;

/// <param name="FailureReason">Why it failed, in a few words. Null unless it failed.</param>
public sealed record PullRequestCheckResponse(
    string Name,
    CheckOutcome Outcome,
    string? DetailsUrl,
    DateTimeOffset? CompletedAt,
    string? FailureReason);
