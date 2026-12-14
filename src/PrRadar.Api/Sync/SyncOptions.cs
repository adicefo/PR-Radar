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
}
