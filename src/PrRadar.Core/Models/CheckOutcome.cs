namespace PrRadar.Core.Models;

/// <summary>A CI check or commit status reduced to what matters for scoring.</summary>
public enum CheckOutcome
{
    /// <summary>Queued or still running.</summary>
    Pending,

    Passed,

    /// <summary>Failed, errored, timed out, was cancelled or needs action.</summary>
    Failed,

    /// <summary>Skipped, neutral or stale: neither passing nor failing.</summary>
    Skipped,
}
