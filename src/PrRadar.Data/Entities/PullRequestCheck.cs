using PrRadar.Core.Models;

namespace PrRadar.Data.Entities;

/// <summary>A CI check run or commit status on the pull request's head commit.</summary>
public sealed class PullRequestCheck
{
    public long Id { get; set; }

    public int PullRequestId { get; set; }

    public required string Name { get; set; }

    public CheckOutcome Outcome { get; set; }

    /// <summary>Why it failed, in a few words, such as "Timed out". Null unless it failed. Never holds logs or code.</summary>
    public string? FailureReason { get; set; }

    public string? DetailsUrl { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}
