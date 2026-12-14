using PrRadar.Core.Models;
using PrRadar.Core.Scoring.Signals;

namespace PrRadar.Core.Scoring;

/// <summary>Scores a pull request from 0 to 100. Pure: the same input always gives the same result.</summary>
public static class PullRequestScorer
{
    /// <param name="now">The moment to measure staleness from. Passed in so scoring never reads the clock.</param>
    /// <exception cref="ArgumentException">The options are invalid; see <see cref="ScoringOptions.Validate"/>.</exception>
    public static ScoreResult Score(PullRequestSnapshot pullRequest, ScoringOptions options, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        ArgumentNullException.ThrowIfNull(options);

        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException($"Invalid scoring options: {string.Join(" ", errors)}", nameof(options));
        }

        var riskyMatches = RiskyFilesSignal.FindMatches(pullRequest.Files, Compile(options.RiskyFilePatterns));
        var weights = options.Weights;

        SignalResult[] signals =
        [
            SizeSignal.Evaluate(pullRequest.Files, options),
            StalenessSignal.Evaluate(pullRequest, options, now),
            RiskyFilesSignal.Evaluate(riskyMatches, weights.RiskyFiles),
            ReviewStateSignal.Evaluate(pullRequest, weights.ReviewState),
            CiStatusSignal.Evaluate(pullRequest.Checks, weights.CiStatus),
            TestCoverageSignal.Evaluate(
                pullRequest.Files,
                Compile(options.TestFilePatterns),
                Compile(options.SourceFilePatterns),
                weights.TestCoverage),
        ];

        var score = Math.Min(100, signals.Sum(s => s.Points));
        return new ScoreResult(
            score,
            LevelFor(score, options),
            signals,
            riskyMatches.Select(m => m.Path).ToList());
    }

    public static RiskLevel LevelFor(int score, ScoringOptions options) =>
        score >= options.HighRiskThreshold ? RiskLevel.High
        : score >= options.MediumRiskThreshold ? RiskLevel.Medium
        : RiskLevel.Low;

    private static List<GlobPattern> Compile(IReadOnlyList<string> patterns) =>
        patterns.Select(p => new GlobPattern(p)).ToList();
}
