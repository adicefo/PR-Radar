using PrRadar.Core.Models;

namespace PrRadar.Api.Pulls;

public sealed record PullRequestCheckResponse(
    string Name,
    CheckOutcome Outcome,
    string? DetailsUrl,
    DateTimeOffset? CompletedAt);
