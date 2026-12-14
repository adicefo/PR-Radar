namespace PrRadar.Api.Sync;

/// <param name="OpenPullRequests">Open pull requests now stored for the repository.</param>
/// <param name="DetailsRefreshed">Pull requests whose files and reviews were fetched (new or changed).</param>
/// <param name="ChecksRefreshed">Pull requests whose checks were fetched.</param>
/// <param name="Removed">Pull requests removed because they are no longer open.</param>
public sealed record RepoSyncResult(
    int OpenPullRequests,
    int DetailsRefreshed,
    int ChecksRefreshed,
    int Removed,
    DateTimeOffset SyncedAt);
