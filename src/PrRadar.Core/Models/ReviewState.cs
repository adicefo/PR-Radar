namespace PrRadar.Core.Models;

/// <summary>The state of a submitted pull request review.</summary>
public enum ReviewState
{
    Commented,
    Approved,
    ChangesRequested,

    /// <summary>The review was dismissed, so its approval or change request no longer counts.</summary>
    Dismissed,
}
