namespace PrRadar.Api.GitHub;

public sealed record GitHubRepo(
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
