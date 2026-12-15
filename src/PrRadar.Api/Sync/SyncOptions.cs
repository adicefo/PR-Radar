using System.ComponentModel.DataAnnotations;

namespace PrRadar.Api.Sync;

/// <summary>Background pull request sync settings, from the "Sync" configuration section.</summary>
public sealed class SyncOptions
{
    public const string SectionName = "Sync";

    /// <summary>Turns the background sync off. Manual syncs still work.</summary>
    public bool Enabled { get; set; } = true;

    [Range(1, 1440, ErrorMessage = "Sync:IntervalMinutes must be between 1 and 1440.")]
    public int IntervalMinutes { get; set; } = 15;

    /// <summary>
    /// How many days of closed and merged pull requests to keep (for insights). The first sync of a repository
    /// fetches this much history; older closed pull requests are deleted.
    /// </summary>
    [Range(1, 365, ErrorMessage = "Sync:ClosedHistoryDays must be between 1 and 365.")]
    public int ClosedHistoryDays { get; set; } = 90;

    /// <summary>
    /// Manual syncs one user may start per <see cref="ManualSyncWindowSeconds"/>: across all repositories, or per
    /// repository, depending on <see cref="ManualSyncLimitScope"/>.
    /// </summary>
    [Range(1, 100, ErrorMessage = "Sync:ManualSyncPermitLimit must be between 1 and 100.")]
    public int ManualSyncPermitLimit { get; set; } = 5;

    [Range(1, 3600, ErrorMessage = "Sync:ManualSyncWindowSeconds must be between 1 and 3600.")]
    public int ManualSyncWindowSeconds { get; set; } = 60;

    /// <summary>Whether the manual sync limit counts per user (the default) or per user and repository.</summary>
    [EnumDataType(typeof(ManualSyncLimitScope), ErrorMessage = "Sync:ManualSyncLimitScope must be User or UserAndRepo.")]
    public ManualSyncLimitScope ManualSyncLimitScope { get; set; } = ManualSyncLimitScope.User;
}
