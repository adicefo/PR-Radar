using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub;

/// <summary>A check run or a commit status on a commit, reduced to a <see cref="CheckOutcome"/>.</summary>
/// <param name="FailureReason">Why it failed, in a few words. Null unless it failed.</param>
public sealed record GitHubCheck(
    string Name,
    CheckOutcome Outcome,
    string? DetailsUrl,
    DateTimeOffset? CompletedAt,
    string? FailureReason = null);
