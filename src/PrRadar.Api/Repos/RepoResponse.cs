namespace PrRadar.Api.Repos;

/// <summary>A repository the signed-in user can track.</summary>
/// <param name="IsMember">They own it, collaborate on it or belong to its organization, so they see every pull request.</param>
/// <param name="IsReviewer">They reviewed, or were asked to review, someone else's pull request in it.</param>
public sealed record RepoResponse(
    long Id,
    string Owner,
    string Name,
    string FullName,
    string? Description,
    bool IsPrivate,
    string? Language,
    string DefaultBranch,
    string HtmlUrl,
    DateTimeOffset? PushedAt,
    bool IsMember,
    bool IsReviewer);
