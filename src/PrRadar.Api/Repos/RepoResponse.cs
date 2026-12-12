namespace PrRadar.Api.Repos;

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
    DateTimeOffset? PushedAt);
