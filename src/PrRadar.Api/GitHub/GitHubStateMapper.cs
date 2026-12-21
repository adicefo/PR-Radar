using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub;

/// <summary>
/// Turns GitHub's raw state strings (as the REST API sends them) into PR Radar's states. Kept free of Octokit types
/// so the rules can be tested on their own.
/// </summary>
public static class GitHubStateMapper
{
    public const int MaxFailureReasonLength = 200;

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

    /// <summary>
    /// Why a check run failed, such as "Timed out" or "Failed: 3 tests failed". Only the short output title is used:
    /// the summary, text and annotations can contain source code.
    /// </summary>
    public static string ToFailureReason(string? conclusion, string? outputTitle)
    {
        var result = Normalize(conclusion) switch
        {
            "timed_out" => "Timed out",
            "cancelled" => "Cancelled",
            "action_required" => "Action required",
            "startup_failure" => "Failed to start",
            _ => "Failed",
        };

        var title = ToSingleLine(outputTitle);
        return Shorten(title.Length == 0 ? result : $"{result}: {title}");
    }

    /// <summary>Why a commit status failed: its own description, or just "Failed" when it has none.</summary>
    public static string ToFailureReason(string? description)
    {
        var text = ToSingleLine(description);
        return text.Length == 0 ? "Failed" : Shorten(text);
    }

    /// <summary>Collapses line breaks, control characters and repeated spaces.</summary>
    private static string ToSingleLine(string? text) =>
        string.Join(' ', new string((text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string Shorten(string text)
    {
        if (text.Length <= MaxFailureReasonLength)
        {
            return text;
        }

        // Never cut an emoji (a surrogate pair) in half: PostgreSQL rejects the broken character.
        var end = MaxFailureReasonLength - 1;
        return (char.IsHighSurrogate(text[end - 1]) ? text[..(end - 1)] : text[..end]) + "…";
    }

    private static string Normalize(string? value) =>
        (value ?? string.Empty).Trim().Replace(' ', '_').ToLowerInvariant();
}
