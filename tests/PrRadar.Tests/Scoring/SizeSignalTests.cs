using PrRadar.Core.Scoring;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class SizeSignalTests
{
    private static readonly ScoringOptions Options = new()
    {
        Weights = new SignalWeights { Size = 20 },
        LargeChangeLines = 1000,
        LargeChangeFiles = 40,
    };

    [Fact]
    public void Scores_lines_changed_against_the_large_change_threshold()
    {
        var result = SizeSignal.Evaluate([File("a.cs", 300, 200)], Options);

        Assert.Equal(10, result.Points); // 500 of 1000 lines = half of 20
        Assert.Equal(20, result.MaxPoints);
        Assert.Equal("+300 / -200 across 1 file", result.Reason);
    }

    [Fact]
    public void Uses_the_file_count_when_it_is_further_along_than_the_lines()
    {
        var files = Enumerable.Range(0, 30).Select(i => File($"f{i}.cs", 1, 0)).ToList();

        var result = SizeSignal.Evaluate(files, Options);

        Assert.Equal(15, result.Points); // 30 of 40 files = three quarters of 20
        Assert.Equal("+30 / -0 across 30 files", result.Reason);
    }

    [Fact]
    public void Gives_full_points_exactly_at_the_threshold()
    {
        Assert.Equal(20, SizeSignal.Evaluate([File("a.cs", 1000, 0)], Options).Points);
    }

    [Fact]
    public void Caps_points_above_the_threshold_and_formats_large_numbers()
    {
        var result = SizeSignal.Evaluate([File("a.cs", 12_400, 3_100)], Options);

        Assert.Equal(20, result.Points);
        Assert.Equal("+12,400 / -3,100 across 1 file", result.Reason);
    }

    [Fact]
    public void Gives_no_points_for_no_files()
    {
        var result = SizeSignal.Evaluate([], Options);

        Assert.Equal(0, result.Points);
        Assert.Equal("No file changes", result.Reason);
    }

    [Fact]
    public void Gives_no_points_when_the_weight_is_zero()
    {
        var options = Options with { Weights = new SignalWeights { Size = 0 } };

        Assert.Equal(0, SizeSignal.Evaluate([File("a.cs", 5000, 0)], options).Points);
    }
}
