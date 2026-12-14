namespace PrRadar.Api.GitHub;

/// <summary>An open pull request from the list endpoint. Line counts come from its files, fetched separately.</summary>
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
    IReadOnlyList<string> Labels);
