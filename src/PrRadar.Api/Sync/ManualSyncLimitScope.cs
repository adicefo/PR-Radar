namespace PrRadar.Api.Sync;

/// <summary>What one manual sync rate limit counts.</summary>
public enum ManualSyncLimitScope
{
    /// <summary>All of a user's manual syncs, across every repository. Protects their GitHub token's budget.</summary>
    User,

    /// <summary>A user's manual syncs of one repository. Allows syncing many repositories in quick succession.</summary>
    UserAndRepo,
}
