namespace PrRadar.Data.Entities;

/// <summary>
/// A pull request, as last synced from GitHub. Only metadata is stored: no description, source code or diffs.
/// Open pull requests are scored; closed and merged ones are kept for a while (<c>Sync:ClosedHistoryDays</c>) for
/// insights.
/// </summary>
public sealed class PullRequest
{
    public int Id { get; set; }

    public int TrackedRepositoryId { get; set; }

    public TrackedRepository TrackedRepository { get; set; } = null!;

    public long GitHubId { get; set; }

    public int Number { get; set; }

    public required string Title { get; set; }

    public required string AuthorLogin { get; set; }

    public string? AuthorAvatarUrl { get; set; }

    public bool IsDraft { get; set; }

    public PullRequestState State { get; set; }

    /// <summary>When it was closed or merged; null while open.</summary>
    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>When it was merged; null unless <see cref="State"/> is <see cref="PullRequestState.Merged"/>.</summary>
    public DateTimeOffset? MergedAt { get; set; }

    public required string HtmlUrl { get; set; }

    public required string BaseBranch { get; set; }

    public required string HeadBranch { get; set; }

    /// <summary>The head commit. Checks are fetched for this commit.</summary>
    public required string HeadSha { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>GitHub's updated_at. When it is unchanged since the last sync, files and reviews are not fetched again.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Lines added across <see cref="Files"/>.</summary>
    public int Additions { get; set; }

    /// <summary>Lines deleted across <see cref="Files"/>.</summary>
    public int Deletions { get; set; }

    public int ChangedFiles { get; set; }

    /// <summary>Logins of users asked to review who have not reviewed yet.</summary>
    public List<string> RequestedReviewers { get; set; } = [];

    /// <summary>Slugs of teams asked to review (the team's organization is the repository owner).</summary>
    public List<string> RequestedTeams { get; set; } = [];

    public List<string> Labels { get; set; } = [];

    /// <summary>
    /// Unresolved review threads plus conversation comments that are not hidden (the count only, never their text);
    /// null until first counted.
    /// </summary>
    public int? UnresolvedThreads { get; set; }

    /// <summary>
    /// When files and reviews were last fetched; null if never, which is the case for a pull request first seen
    /// after it was already closed (only its summary is stored, so line counts are 0).
    /// </summary>
    public DateTimeOffset? DetailsSyncedAt { get; set; }

    /// <summary>When checks were last fetched; null if never.</summary>
    public DateTimeOffset? ChecksSyncedAt { get; set; }

    public List<PullRequestFile> Files { get; set; } = [];

    public List<PullRequestReview> Reviews { get; set; } = [];

    public List<PullRequestCheck> Checks { get; set; } = [];
}
