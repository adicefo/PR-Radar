namespace PrRadar.Data.Entities;

/// <summary>
/// An open pull request, as last synced from GitHub. Only metadata is stored: no description, source code or diffs.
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

    /// <summary>When files and reviews were last fetched.</summary>
    public DateTimeOffset DetailsSyncedAt { get; set; }

    /// <summary>When checks were last fetched.</summary>
    public DateTimeOffset ChecksSyncedAt { get; set; }

    public List<PullRequestFile> Files { get; set; } = [];

    public List<PullRequestReview> Reviews { get; set; } = [];

    public List<PullRequestCheck> Checks { get; set; } = [];
}
