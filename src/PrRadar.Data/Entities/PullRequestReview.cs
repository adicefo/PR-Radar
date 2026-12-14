using PrRadar.Core.Models;

namespace PrRadar.Data.Entities;

/// <summary>A submitted review: who, what state and when. Review text is not stored.</summary>
public sealed class PullRequestReview
{
    public long Id { get; set; }

    public int PullRequestId { get; set; }

    public long GitHubId { get; set; }

    public required string ReviewerLogin { get; set; }

    public ReviewState State { get; set; }

    public DateTimeOffset SubmittedAt { get; set; }
}
