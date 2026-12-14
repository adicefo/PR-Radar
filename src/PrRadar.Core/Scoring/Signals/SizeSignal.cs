using System.Globalization;
using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Bigger changes are harder to review. Points grow linearly with lines changed or files touched, whichever is
/// further along, and reach the full weight at <see cref="ScoringOptions.LargeChangeLines"/> or
/// <see cref="ScoringOptions.LargeChangeFiles"/>.
/// </summary>
public static class SizeSignal
{
    public static SignalResult Evaluate(IReadOnlyList<FileChange> files, ScoringOptions options)
    {
        var weight = options.Weights.Size;
        if (files.Count == 0)
        {
            return SignalResult.FromFraction(ScoringSignal.Size, 0, weight, "No file changes");
        }

        var additions = files.Sum(f => (long)f.Additions);
        var deletions = files.Sum(f => (long)f.Deletions);

        var linesFraction = (double)(additions + deletions) / options.LargeChangeLines;
        var filesFraction = (double)files.Count / options.LargeChangeFiles;

        var reason = string.Create(
            CultureInfo.InvariantCulture,
            $"+{additions:N0} / -{deletions:N0} across {Plural.Of(files.Count, "file")}");

        return SignalResult.FromFraction(ScoringSignal.Size, Math.Max(linesFraction, filesFraction), weight, reason);
    }
}
