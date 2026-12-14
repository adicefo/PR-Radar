namespace PrRadar.Api.Repos;

/// <summary>The outcome of a manual sync of one repository.</summary>
public sealed record RepoSyncResponse(
    string FullName,
    int OpenPullRequests,
    int DetailsRefreshed,
    int ChecksRefreshed,
    int Removed,
    DateTimeOffset SyncedAt);
