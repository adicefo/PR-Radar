using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Some files, such as migrations, CI config, auth code and dependency manifests, need extra care. Each kind of
/// risky file (each distinct pattern matched) is worth half the weight, so two or more kinds give the full weight.
/// </summary>
public static class RiskyFilesSignal
{
    /// <summary>Each changed file that matches a pattern, with the first pattern it matched.</summary>
    public static IReadOnlyList<RiskyFileMatch> FindMatches(IReadOnlyList<FileChange> files, IReadOnlyList<GlobPattern> patterns)
    {
        var matches = new List<RiskyFileMatch>();
        foreach (var file in files)
        {
            var pattern = patterns.FirstOrDefault(p => p.IsMatch(file.Path));
            if (pattern is not null)
            {
                matches.Add(new RiskyFileMatch(file.Path, pattern.Pattern));
            }
        }

        return matches;
    }

    public static SignalResult Evaluate(IReadOnlyList<RiskyFileMatch> matches, int weight)
    {
        if (matches.Count == 0)
        {
            return SignalResult.FromFraction(ScoringSignal.RiskyFiles, 0, weight, "No risky files touched");
        }

        var byPattern = matches
            .GroupBy(m => m.Pattern, StringComparer.Ordinal)
            .Select(g => $"{g.Key} ({Plural.Of(g.Count(), "file")})")
            .ToList();

        var reason = $"Touches risky files: {Plural.List(byPattern)}";
        return SignalResult.FromFraction(ScoringSignal.RiskyFiles, byPattern.Count / 2.0, weight, reason);
    }
}
