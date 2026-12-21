using PrRadar.Core.Models;
using PrRadar.Core.Scoring;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class PullRequestScorerTests
{
    [Fact]
    public void A_small_approved_green_pull_request_is_low_risk()
    {
        var pr = Create(
            files: [File("src/Api/Program.cs", 10, 2), File("tests/PrRadar.Tests/ProgramTests.cs", 20, 0)],
            reviews: [Review("bob", ReviewState.Approved)],
            checks: [Check("build", CheckOutcome.Passed)]);

        var result = PullRequestScorer.Score(pr, ScoringOptions.Default, Now);

        Assert.Equal(1, result.Score); // only the size signal: 32 of 1000 lines
        Assert.Equal(RiskLevel.Low, result.Level);
        Assert.Empty(result.FlaggedFiles);
    }

    [Fact]
    public void A_large_stale_unreviewed_failing_migration_is_high_risk()
    {
        var pr = Create(
            createdAt: Now.AddDays(-20),
            files: [File("src/Data/Migrations/0002_Big.cs", 1500, 300), File("src/Data/Data.csproj", 1, 1)],
            checks: [Check("build", CheckOutcome.Failed)],
            unresolvedThreads: 3);

        var result = PullRequestScorer.Score(pr, ScoringOptions.Default, Now);

        Assert.Equal(100, result.Score); // every signal at its full weight
        Assert.Equal(RiskLevel.High, result.Level);
        Assert.Equal(["src/Data/Migrations/0002_Big.cs", "src/Data/Data.csproj"], result.FlaggedFiles);
    }

    [Fact]
    public void Returns_every_signal_in_a_fixed_order_with_a_reason()
    {
        var result = PullRequestScorer.Score(Create(), ScoringOptions.Default, Now);

        Assert.Equal(Enum.GetValues<ScoringSignal>(), result.Signals.Select(s => s.Signal));
        Assert.All(result.Signals, s => Assert.False(string.IsNullOrWhiteSpace(s.Reason)));
    }

    [Fact]
    public void The_score_is_the_sum_of_the_signal_points()
    {
        var pr = Create(createdAt: Now.AddDays(-3), files: [File("src/App.cs", 100, 0)]);

        var result = PullRequestScorer.Score(pr, ScoringOptions.Default, Now);

        Assert.Equal(result.Signals.Sum(s => s.Points), result.Score);
    }

    [Fact]
    public void An_empty_pull_request_scores_only_what_is_missing()
    {
        var result = PullRequestScorer.Score(Create(), ScoringOptions.Default, Now);

        // No reviewer (15) and no CI checks (8); nothing else applies.
        Assert.Equal(23, result.Score);
        Assert.Equal(RiskLevel.Low, result.Level);
    }

    [Fact]
    public void Caps_the_score_at_100_when_weights_add_up_to_more()
    {
        var options = new ScoringOptions
        {
            Weights = new SignalWeights { Size = 100, Staleness = 100, RiskyFiles = 100, ReviewState = 100, CiStatus = 100, TestCoverage = 100, UnresolvedComments = 100 },
        };
        var pr = Create(files: [File("Migrations/0001_Init.cs", 5000, 0)]);

        Assert.Equal(100, PullRequestScorer.Score(pr, options, Now).Score);
    }

    [Fact]
    public void Uses_the_patterns_passed_in()
    {
        var options = new ScoringOptions { RiskyFilePatterns = ["*.md"] };
        var pr = Create(files: [File("Migrations/0001_Init.cs"), File("README.md")]);

        Assert.Equal(["README.md"], PullRequestScorer.Score(pr, options, Now).FlaggedFiles);
    }

    [Theory]
    [InlineData(29, RiskLevel.Low)]
    [InlineData(30, RiskLevel.Medium)]
    [InlineData(59, RiskLevel.Medium)]
    [InlineData(60, RiskLevel.High)]
    [InlineData(0, RiskLevel.Low)]
    [InlineData(100, RiskLevel.High)]
    public void Maps_scores_to_levels_at_the_threshold_boundaries(int score, RiskLevel expected)
    {
        Assert.Equal(expected, PullRequestScorer.LevelFor(score, ScoringOptions.Default));
    }

    [Fact]
    public void Rejects_invalid_options()
    {
        var options = new ScoringOptions { StaleAfterDays = 0 };

        var error = Assert.Throws<ArgumentException>(() => PullRequestScorer.Score(Create(), options, Now));
        Assert.Contains("StaleAfterDays", error.Message);
    }

    [Fact]
    public void ScoreAll_gives_the_same_results_as_scoring_one_at_a_time_in_input_order()
    {
        PullRequestSnapshot[] pullRequests =
        [
            Create(files: [File("src/App.cs", 10, 2)], checks: [Check("build", CheckOutcome.Passed)]) with { Number = 1 },
            Create(createdAt: Now.AddDays(-20), files: [File("src/Migrations/0002.cs", 1500, 0)]) with { Number = 2 },
            Create(isDraft: true) with { Number = 3 },
        ];

        var all = PullRequestScorer.ScoreAll(pullRequests, ScoringOptions.Default, Now);

        Assert.Equal(3, all.Count);
        for (var i = 0; i < pullRequests.Length; i++)
        {
            var single = PullRequestScorer.Score(pullRequests[i], ScoringOptions.Default, Now);
            Assert.Equal((single.Score, single.Level), (all[i].Score, all[i].Level));
            Assert.Equal(single.Signals, all[i].Signals);
            Assert.Equal(single.FlaggedFiles, all[i].FlaggedFiles);
        }
    }

    [Fact]
    public void ScoreAll_of_no_pull_requests_is_empty()
    {
        Assert.Empty(PullRequestScorer.ScoreAll([], ScoringOptions.Default, Now));
    }

    [Fact]
    public void ScoreAll_rejects_invalid_options_even_with_no_pull_requests()
    {
        var options = new ScoringOptions { HighRiskThreshold = 101 };

        Assert.Throws<ArgumentException>(() => PullRequestScorer.ScoreAll([], options, Now));
    }
}
