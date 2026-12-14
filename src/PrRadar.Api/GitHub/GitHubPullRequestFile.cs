namespace PrRadar.Api.GitHub;

/// <summary>A changed file's path and line counts. The patch GitHub sends is dropped and never stored.</summary>
public sealed record GitHubPullRequestFile(
    string Path,
    string? PreviousPath,
    string Status,
    int Additions,
    int Deletions);
