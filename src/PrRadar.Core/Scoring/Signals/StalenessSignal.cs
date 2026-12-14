using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Pull requests that sit idle, or wait a long time for their first review, get forgotten. Points grow linearly
/// with days idle (or days waiting, whichever is longer): half the weight at
/// <see cref="ScoringOptions.StaleAfterDays"/> and the full weight at twice that.
/// Drafts are not waiting for review, so only their inactivity counts.
/// </summary>
public static class StalenessSignal
{
    public static SignalResult Evaluate(PullRequestSnapshot pullRequest, ScoringOptions options, DateTimeOffset now)
    {
        var weight = options.Weights.Staleness;
        var idleDays = WholeDaysBetween(pullRequest.UpdatedAt, now);
        var waitingDays = IsWaitingForFirstReview(pullRequest) ? WholeDaysBetween(pullRequest.CreatedAt, now) : 0;

        var fraction = Math.Max(idleDays, waitingDays) / (2.0 * options.StaleAfterDays);

        string reason;
        if (waitingDays >= 1 && idleDays >= 1)
        {
            reason = $"Waiting {Plural.Of(waitingDays, "day")} for a first review, no activity for {Plural.Of(idleDays, "day")}";
        }
        else if (waitingDays >= 1)
        {
            reason = $"Waiting {Plural.Of(waitingDays, "day")} for a first review";
        }
        else if (idleDays >= 1)
        {
            reason = $"No activity for {Plural.Of(idleDays, "day")}";
        }
        else
        {
            reason = "Active in the last day";
        }

        return SignalResult.FromFraction(ScoringSignal.Staleness, fraction, weight, reason);
    }

    private static bool IsWaitingForFirstReview(PullRequestSnapshot pullRequest) =>
        !pullRequest.IsDraft &&
        !pullRequest.Reviews.Any(r => !string.Equals(r.Reviewer, pullRequest.Author, StringComparison.OrdinalIgnoreCase));

    /// <summary>Full days elapsed, never negative (a timestamp slightly in the future counts as now).</summary>
    private static int WholeDaysBetween(DateTimeOffset from, DateTimeOffset to) =>
        to <= from ? 0 : (int)Math.Min(int.MaxValue, Math.Floor((to - from).TotalDays));
}
