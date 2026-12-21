namespace PrRadar.Core.Models;

/// <summary>Everything the scoring engine needs to know about one open pull request.</summary>
public sealed record PullRequestSnapshot
{
    public required int Number { get; init; }

    public required string Author { get; init; }

    public bool IsDraft { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>When anything last happened on the pull request (push, comment, review, label).</summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    public IReadOnlyList<FileChange> Files { get; init; } = [];

    /// <summary>Users and teams asked to review who have not reviewed yet.</summary>
    public IReadOnlyList<string> RequestedReviewers { get; init; } = [];

    public IReadOnlyList<ReviewSnapshot> Reviews { get; init; } = [];

    public IReadOnlyList<CheckSnapshot> Checks { get; init; } = [];

    /// <summary>Unresolved review threads and open conversation comments; null when not counted yet.</summary>
    public int? UnresolvedThreads { get; init; }
}
