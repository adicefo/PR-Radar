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
        return ScoreAll([pullRequest], options, now)[0];
    }

    /// <summary>
    /// Scores many pull requests with the same options, checking the options and compiling their file patterns
    /// once instead of once per pull request. Results are in the same order as <paramref name="pullRequests"/>.
    /// </summary>
    /// <param name="now">The moment to measure staleness from. Passed in so scoring never reads the clock.</param>
    /// <exception cref="ArgumentException">The options are invalid; see <see cref="ScoringOptions.Validate"/>.</exception>
    public static IReadOnlyList<ScoreResult> ScoreAll(
        IReadOnlyList<PullRequestSnapshot> pullRequests,
        ScoringOptions options,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(options);

        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException($"Invalid scoring options: {string.Join(" ", errors)}", nameof(options));
        }

        var patterns = new CompiledPatterns(
            Compile(options.RiskyFilePatterns),
            Compile(options.TestFilePatterns),
            Compile(options.SourceFilePatterns));

        return pullRequests.Select(pr => ScoreOne(pr, options, patterns, now)).ToList();
    }

    public static RiskLevel LevelFor(int score, ScoringOptions options) =>
        score >= options.HighRiskThreshold ? RiskLevel.High
        : score >= options.MediumRiskThreshold ? RiskLevel.Medium
        : RiskLevel.Low;

    private static ScoreResult ScoreOne(
        PullRequestSnapshot pullRequest,
        ScoringOptions options,
        CompiledPatterns patterns,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);

        var riskyMatches = RiskyFilesSignal.FindMatches(pullRequest.Files, patterns.Risky);
        var weights = options.Weights;

        SignalResult[] signals =
        [
            SizeSignal.Evaluate(pullRequest.Files, options),
            StalenessSignal.Evaluate(pullRequest, options, now),
            RiskyFilesSignal.Evaluate(riskyMatches, weights.RiskyFiles),
            ReviewStateSignal.Evaluate(pullRequest, weights.ReviewState),
            CiStatusSignal.Evaluate(pullRequest.Checks, weights.CiStatus),
            TestCoverageSignal.Evaluate(pullRequest.Files, patterns.Test, patterns.Source, weights.TestCoverage),
            UnresolvedCommentsSignal.Evaluate(pullRequest.UnresolvedThreads, weights.UnresolvedComments),
        ];

        var score = Math.Min(100, signals.Sum(s => s.Points));
        return new ScoreResult(
            score,
            LevelFor(score, options),
            signals,
            riskyMatches.Select(m => m.Path).ToList());
    }

    private static List<GlobPattern> Compile(IReadOnlyList<string> patterns) =>
        patterns.Select(p => new GlobPattern(p)).ToList();

    private sealed record CompiledPatterns(
        IReadOnlyList<GlobPattern> Risky,
        IReadOnlyList<GlobPattern> Test,
        IReadOnlyList<GlobPattern> Source);
}
