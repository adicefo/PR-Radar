using System.ComponentModel.DataAnnotations;

namespace PrRadar.Api.GuestDemo;

/// <summary>
/// Guest demo settings, from the "GuestDemo" configuration section. When enabled, visitors can try PR Radar on
/// made-up data without signing in with GitHub. Works in any environment, next to real users.
/// </summary>
public sealed class GuestDemoOptions
{
    public const string SectionName = "GuestDemo";

    public bool Enabled { get; set; }

    /// <summary>How long a guest session lasts. The guest and their settings are deleted afterwards.</summary>
    [Range(1, 168, ErrorMessage = "GuestDemo:SessionHours must be between 1 and 168.")]
    public int SessionHours { get; set; } = 24;

    /// <summary>Guest sessions one IP address may start per hour, so a script cannot fill the database.</summary>
    [Range(1, 1000, ErrorMessage = "GuestDemo:SessionsPerHourPerAddress must be between 1 and 1000.")]
    public int SessionsPerHourPerAddress { get; set; } = 10;

    public TimeSpan SessionLength => TimeSpan.FromHours(SessionHours);
}
