namespace PrRadar.Data.Entities;

/// <summary>Links a user to a repository they track. Sync uses these users' tokens.</summary>
public sealed class TrackedRepositoryUser
{
    public int TrackedRepositoryId { get; set; }

    public TrackedRepository TrackedRepository { get; set; } = null!;

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }
}
