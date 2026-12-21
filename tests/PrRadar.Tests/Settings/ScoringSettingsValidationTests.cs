using PrRadar.Api.Settings;
using PrRadar.Core.Scoring;

namespace PrRadar.Tests.Settings;

public sealed class ScoringSettingsValidationTests
{
    private static readonly ScoringSettingsDto Defaults = ScoringSettingsService.ToDto(ScoringOptions.Default);

    [Fact]
    public void The_defaults_are_valid()
    {
        Assert.Empty(ScoringSettingsService.Validate(Defaults));
    }

    [Fact]
    public void The_default_settings_are_what_a_user_without_saved_settings_is_scored_with()
    {
        var options = ScoringSettingsService.ToOptions(ScoringSettingsService.DefaultSettings);

        Assert.Equivalent(ScoringOptions.Default, options, strict: true);
        Assert.Empty(options.Validate());
    }

    [Fact]
    public void Round_trips_the_defaults_through_the_dto()
    {
        var options = ScoringSettingsService.ToOptions(Defaults);

        Assert.Equal(ScoringOptions.Default.Weights, options.Weights);
        Assert.Equal(ScoringOptions.Default.RiskyFilePatterns, options.RiskyFilePatterns);
        Assert.Equal(ScoringOptions.Default.StaleAfterDays, options.StaleAfterDays);
    }

    [Fact]
    public void Reports_missing_weights_and_pattern_lists()
    {
        var settings = Defaults with { Weights = null!, TestFilePatterns = null! };

        Assert.Equal(
            ["Weights must not be null.", "TestFilePatterns must not be null."],
            ScoringSettingsService.Validate(settings));
    }

    [Fact]
    public void Accepts_the_most_patterns_allowed_and_rejects_one_more()
    {
        var atLimit = Enumerable.Range(0, ScoringSettingsService.MaxPatternsPerList).Select(i => $"dir{i}/").ToList();

        Assert.Empty(ScoringSettingsService.Validate(Defaults with { RiskyFilePatterns = atLimit }));
        Assert.Equal(
            ["RiskyFilePatterns may hold at most 100 patterns (had 101)."],
            ScoringSettingsService.Validate(Defaults with { RiskyFilePatterns = [.. atLimit, "one-more/"] }));
    }

    [Fact]
    public void Accepts_the_longest_pattern_allowed_and_rejects_a_longer_one()
    {
        var longest = new string('a', ScoringSettingsService.MaxPatternLength);

        Assert.Empty(ScoringSettingsService.Validate(Defaults with { SourceFilePatterns = [longest] }));
        Assert.Equal(
            ["SourceFilePatterns patterns must be at most 200 characters long."],
            ScoringSettingsService.Validate(Defaults with { SourceFilePatterns = [longest + "a"] }));
    }

    [Fact]
    public void Empty_pattern_lists_are_allowed()
    {
        Assert.Empty(ScoringSettingsService.Validate(Defaults with { RiskyFilePatterns = [], TestFilePatterns = [], SourceFilePatterns = [] }));
    }

    [Fact]
    public void Passes_on_the_scoring_engines_own_errors()
    {
        var settings = Defaults with
        {
            Weights = Defaults.Weights with { Size = 101 },
            MediumRiskThreshold = 70,
            HighRiskThreshold = 60,
            RiskyFilePatterns = ["  "],
        };

        Assert.Equal(
            [
                "The Size weight must be between 0 and 100 (was 101).",
                "MediumRiskThreshold must not be higher than HighRiskThreshold.",
                "RiskyFilePatterns must not contain blank patterns.",
            ],
            ScoringSettingsService.Validate(settings));
    }

    [Fact]
    public void Weights_may_add_up_to_exactly_100_points()
    {
        var weights = new SignalWeightsDto { Size = 50, Staleness = 50, RiskyFiles = 0, ReviewState = 0, CiStatus = 0, TestCoverage = 0, UnresolvedComments = 0 };

        Assert.Empty(ScoringSettingsService.Validate(Defaults with { Weights = weights }));
    }

    [Fact]
    public void Weights_below_100_points_are_allowed()
    {
        Assert.Empty(ScoringSettingsService.Validate(Defaults with { Weights = Defaults.Weights with { Size = 14 } }));
    }

    [Fact]
    public void Weights_adding_up_to_more_than_100_points_are_rejected()
    {
        Assert.Equal(
            ["Weights must add up to at most 100 points (they add up to 101)."],
            ScoringSettingsService.Validate(Defaults with { Weights = Defaults.Weights with { UnresolvedComments = 11 } }));
    }

    [Fact]
    public void All_weights_at_zero_are_allowed()
    {
        var zero = new SignalWeightsDto { Size = 0, Staleness = 0, RiskyFiles = 0, ReviewState = 0, CiStatus = 0, TestCoverage = 0, UnresolvedComments = 0 };

        Assert.Empty(ScoringSettingsService.Validate(Defaults with { Weights = zero }));
    }

    [Fact]
    public void A_null_pattern_inside_a_list_is_reported_as_blank()
    {
        Assert.Equal(
            ["TestFilePatterns must not contain blank patterns."],
            ScoringSettingsService.Validate(Defaults with { TestFilePatterns = [null!] }));
    }

    [Fact]
    public void Trims_patterns()
    {
        var options = ScoringSettingsService.ToOptions(Defaults with { RiskyFilePatterns = ["  infra/ "] });

        Assert.Equal(["infra/"], options.RiskyFilePatterns);
    }
}
