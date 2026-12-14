using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub;

/// <summary>
/// Turns GitHub's raw state strings (as the REST API sends them) into PR Radar's states. Kept free of Octokit types
/// so the rules can be tested on their own.
/// </summary>
public static class GitHubStateMapper
{
    /// <summary>Returns null for reviews that should be ignored, such as PENDING (not yet submitted).</summary>
    public static ReviewState? ToReviewState(string? state) => Normalize(state) switch
    {
        "approved" => ReviewState.Approved,
        "changes_requested" => ReviewState.ChangesRequested,
        "commented" => ReviewState.Commented,
        "dismissed" => ReviewState.Dismissed,
        _ => null,
    };

    /// <param name="status">queued, in_progress, completed, waiting, requested or pending.</param>
    /// <param name="conclusion">Set once the run has completed.</param>
    public static CheckOutcome ToCheckOutcome(string? status, string? conclusion)
    {
        if (Normalize(status) != "completed")
        {
            return CheckOutcome.Pending;
        }

        return Normalize(conclusion) switch
        {
            "success" => CheckOutcome.Passed,
            "neutral" or "skipped" or "stale" => CheckOutcome.Skipped,
            // failure, timed_out, cancelled, action_required, startup_failure, and anything GitHub adds later.
            _ => CheckOutcome.Failed,
        };
    }

    /// <param name="state">A commit status state: pending, success, error or failure.</param>
    public static CheckOutcome ToCheckOutcome(string? state) => Normalize(state) switch
    {
        "success" => CheckOutcome.Passed,
        "pending" => CheckOutcome.Pending,
        _ => CheckOutcome.Failed,
    };

    private static string Normalize(string? value) =>
        (value ?? string.Empty).Trim().Replace(' ', '_').ToLowerInvariant();
}
