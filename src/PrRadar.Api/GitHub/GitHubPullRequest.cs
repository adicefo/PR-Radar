namespace PrRadar.Api.GitHub;

/// <summary>A pull request from the list endpoint. Line counts come from its files, fetched separately.</summary>
/// <param name="ClosedAt">When it was closed or merged; null while open.</param>
/// <param name="MergedAt">When it was merged; null if it is open or was closed without merging.</param>
public sealed record GitHubPullRequest(
    long Id,
    int Number,
    string Title,
    string AuthorLogin,
    string? AuthorAvatarUrl,
    bool IsDraft,
    string HtmlUrl,
    string BaseBranch,
    string HeadBranch,
    string HeadSha,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<string> RequestedReviewers,
    IReadOnlyList<string> RequestedTeams,
    IReadOnlyList<string> Labels,
    DateTimeOffset? ClosedAt = null,
    DateTimeOffset? MergedAt = null);
