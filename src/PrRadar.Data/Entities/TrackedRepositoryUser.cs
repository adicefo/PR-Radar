namespace PrRadar.Data.Entities;

/// <summary>Links a user to a repository they track. Sync uses these users' tokens.</summary>
public sealed class TrackedRepositoryUser
{
    public int TrackedRepositoryId { get; set; }

    public TrackedRepository TrackedRepository { get; set; } = null!;

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    /// <summary>
    /// The user reviews here but does not own, collaborate on or belong to the repository. They only see the pull
    /// requests they review.
    /// </summary>
    public bool ReviewerOnly { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
