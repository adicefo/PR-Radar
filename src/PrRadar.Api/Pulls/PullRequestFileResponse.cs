namespace PrRadar.Api.Pulls;

/// <param name="Status">GitHub's file status: added, modified, removed, renamed, copied, changed or unchanged.</param>
/// <param name="IsRisky">The path matches one of the user's risky-file patterns.</param>
public sealed record PullRequestFileResponse(
    string Path,
    string? PreviousPath,
    string Status,
    int Additions,
    int Deletions,
    bool IsRisky);
