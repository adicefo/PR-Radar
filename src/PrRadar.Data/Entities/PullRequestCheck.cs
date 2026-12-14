using PrRadar.Core.Models;

namespace PrRadar.Data.Entities;

/// <summary>A CI check run or commit status on the pull request's head commit.</summary>
public sealed class PullRequestCheck
{
    public long Id { get; set; }

    public int PullRequestId { get; set; }

    public required string Name { get; set; }

    public CheckOutcome Outcome { get; set; }

    public string? DetailsUrl { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}
