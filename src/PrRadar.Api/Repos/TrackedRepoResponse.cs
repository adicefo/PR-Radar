namespace PrRadar.Api.Repos;

/// <summary>A repository the signed-in user tracks, with its sync state.</summary>
/// <param name="Id">PR Radar's id for the tracked repository (not GitHub's).</param>
/// <param name="OpenPullRequests">Open pull requests stored from the last sync that the user may see.</param>
/// <param name="LastSyncedAt">When the last sync finished; null until the first one does.</param>
/// <param name="LastSyncError">Why the last sync attempt failed; null after a successful sync.</param>
/// <param name="ReviewerOnly">The user only reviews here, so they see just the pull requests they review.</param>
public sealed record TrackedRepoResponse(
    int Id,
    string Owner,
    string Name,
    string FullName,
    bool IsPrivate,
    string HtmlUrl,
    int OpenPullRequests,
    DateTimeOffset? LastSyncedAt,
    string? LastSyncError,
    DateTimeOffset? LastSyncErrorAt,
    bool ReviewerOnly);
