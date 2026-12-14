using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Failing checks give the full weight, missing (or only skipped) checks half, running checks a quarter, and
/// passing checks nothing. Checks with the same name (GitHub can report one as both a check run and a commit
/// status) count once, with their worst outcome.
/// </summary>
public static class CiStatusSignal
{
    public static SignalResult Evaluate(IReadOnlyList<CheckSnapshot> checks, int weight)
    {
        if (checks.Count == 0)
        {
            return Result(0.5, "No CI checks reported");
        }

        var outcomes = checks
            .GroupBy(c => c.Name, StringComparer.Ordinal)
            .Select(g => new CheckSnapshot(g.Key, g.MaxBy(c => Severity(c.Outcome))!.Outcome))
            .ToList();

        var failed = outcomes.Where(c => c.Outcome == CheckOutcome.Failed).Select(c => c.Name).ToList();
        if (failed.Count > 0)
        {
            return Result(1, $"{Plural.Of(failed.Count, "check")} failing: {Plural.List(failed)}");
        }

        var pending = outcomes.Count(c => c.Outcome == CheckOutcome.Pending);
        if (pending > 0)
        {
            return Result(0.25, $"{Plural.Of(pending, "check")} still running");
        }

        var passed = outcomes.Count(c => c.Outcome == CheckOutcome.Passed);
        var skipped = outcomes.Count - passed;
        if (passed == 0)
        {
            return Result(0.5, $"All {Plural.Of(skipped, "check")} skipped");
        }

        return skipped == 0
            ? Result(0, passed == 1 ? "1 check passing" : $"All {Plural.Of(passed, "check")} passing")
            : Result(0, $"{Plural.Of(passed, "check")} passing, {Plural.Of(skipped, "skipped", "skipped")}");

        SignalResult Result(double fraction, string reason) =>
            SignalResult.FromFraction(ScoringSignal.CiStatus, fraction, weight, reason);
    }

    private static int Severity(CheckOutcome outcome) => outcome switch
    {
        CheckOutcome.Failed => 3,
        CheckOutcome.Pending => 2,
        CheckOutcome.Passed => 1,
        _ => 0,
    };
}
