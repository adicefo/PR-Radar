using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// A hint, not a measurement: source files changed without any test file changing gives the full weight.
/// </summary>
public static class TestCoverageSignal
{
    public static SignalResult Evaluate(
        IReadOnlyList<FileChange> files,
        IReadOnlyList<GlobPattern> testPatterns,
        IReadOnlyList<GlobPattern> sourcePatterns,
        int weight)
    {
        var testFiles = 0;
        var sourceFiles = 0;
        foreach (var file in files)
        {
            if (testPatterns.Any(p => p.IsMatch(file.Path)))
            {
                testFiles++;
            }
            else if (sourcePatterns.Any(p => p.IsMatch(file.Path)))
            {
                sourceFiles++;
            }
        }

        if (sourceFiles == 0)
        {
            return Result(0, "No source code changed");
        }

        return testFiles > 0
            ? Result(0, $"{Plural.Of(testFiles, "test file")} changed alongside {Plural.Of(sourceFiles, "source file")}")
            : Result(1, $"No test files modified ({Plural.Of(sourceFiles, "source file")} changed)");

        SignalResult Result(double fraction, string reason) =>
            SignalResult.FromFraction(ScoringSignal.TestCoverage, fraction, weight, reason);
    }
}
