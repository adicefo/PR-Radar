using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring;

/// <summary>
/// Counts each check once. GitHub can report one check as both a check run and a commit status; those share a name.
/// </summary>
public static class CheckRollup
{
    /// <summary>One entry per check name, in the order names first appear, each with its worst outcome.</summary>
    public static IReadOnlyList<CheckSnapshot> WorstPerName(IEnumerable<CheckSnapshot> checks) =>
        checks
            .GroupBy(c => c.Name, StringComparer.Ordinal)
            .Select(g => new CheckSnapshot(g.Key, g.MaxBy(c => Severity(c.Outcome))!.Outcome))
            .ToList();

    private static int Severity(CheckOutcome outcome) => outcome switch
    {
        CheckOutcome.Failed => 3,
        CheckOutcome.Pending => 2,
        CheckOutcome.Passed => 1,
        _ => 0,
    };
}
