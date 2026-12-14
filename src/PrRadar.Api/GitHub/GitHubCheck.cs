using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub;

/// <summary>A check run or a commit status on a commit, reduced to a <see cref="CheckOutcome"/>.</summary>
public sealed record GitHubCheck(string Name, CheckOutcome Outcome, string? DetailsUrl, DateTimeOffset? CompletedAt);
