using PrRadar.Core.Scoring;

namespace PrRadar.Tests.Scoring;

public sealed class ScoringOptionsTests
{
    [Fact]
    public void The_defaults_are_valid_and_the_weights_add_up_to_100()
    {
        var options = ScoringOptions.Default;

        Assert.Empty(options.Validate());
        Assert.Equal(100, Enum.GetValues<ScoringSignal>().Sum(options.Weights.For));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Rejects_a_weight_outside_0_to_100(int weight)
    {
        var options = new ScoringOptions { Weights = new SignalWeights { CiStatus = weight } };

        Assert.Contains(options.Validate(), e => e.Contains("CiStatus", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Accepts_weights_at_the_boundaries(int weight)
    {
        var options = new ScoringOptions { Weights = new SignalWeights { CiStatus = weight } };

        Assert.Empty(options.Validate());
    }

    [Fact]
    public void Rejects_a_medium_threshold_above_the_high_threshold()
    {
        var options = new ScoringOptions { MediumRiskThreshold = 70, HighRiskThreshold = 60 };

        Assert.Single(options.Validate());
    }

    [Fact]
    public void Rejects_blank_patterns()
    {
        var options = new ScoringOptions { RiskyFilePatterns = ["*.sql", " "] };

        Assert.Contains(options.Validate(), e => e.Contains("RiskyFilePatterns", StringComparison.Ordinal));
    }

    [Fact]
    public void Accepts_empty_pattern_lists()
    {
        var options = new ScoringOptions { RiskyFilePatterns = [], TestFilePatterns = [], SourceFilePatterns = [] };

        Assert.Empty(options.Validate());
    }

    [Fact]
    public void Rejects_zero_thresholds_for_size()
    {
        var options = new ScoringOptions { LargeChangeLines = 0, LargeChangeFiles = 0 };

        Assert.Equal(2, options.Validate().Count);
    }
}
