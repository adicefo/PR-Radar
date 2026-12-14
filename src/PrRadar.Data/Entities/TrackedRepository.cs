namespace PrRadar.Data.Entities;

/// <summary>
/// A GitHub repository someone chose to watch. Its open pull requests are synced in the background and shared by
/// every user tracking it.
/// </summary>
public sealed class TrackedRepository
{
    public int Id { get; set; }

    /// <summary>GitHub's numeric repository id. Stable across renames and transfers, so sync calls use it.</summary>
    public long GitHubId { get; set; }

    public required string Owner { get; set; }

    public required string Name { get; set; }

    public bool IsPrivate { get; set; }

    public required string DefaultBranch { get; set; }

    public required string HtmlUrl { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the last sync finished successfully; null until the first one does.</summary>
    public DateTimeOffset? LastSyncedAt { get; set; }

    /// <summary>When the last sync attempt failed, a short description of why. Cleared by a successful sync.</summary>
    public string? LastSyncError { get; set; }

    public DateTimeOffset? LastSyncErrorAt { get; set; }

    public List<TrackedRepositoryUser> Users { get; set; } = [];

    public List<PullRequest> PullRequests { get; set; } = [];
}
