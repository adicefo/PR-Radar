using PrRadar.Core.Models;
using PrRadar.Core.Scoring;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class TestCoverageSignalTests
{
    private const int Weight = 5;

    private static readonly GlobPattern[] TestPatterns =
        ScoringOptions.DefaultTestFilePatterns.Select(p => new GlobPattern(p)).ToArray();

    private static readonly GlobPattern[] SourcePatterns =
        ScoringOptions.DefaultSourceFilePatterns.Select(p => new GlobPattern(p)).ToArray();

    [Fact]
    public void Gives_the_full_weight_when_source_changes_without_tests()
    {
        var result = Evaluate([File("src/Api/Program.cs"), File("web/src/App.tsx"), File("README.md")]);

        Assert.Equal(5, result.Points);
        Assert.Equal(5, result.MaxPoints);
        Assert.Equal("No test files modified (2 source files changed)", result.Reason);
    }

    [Theory]
    [InlineData("tests/PrRadar.Tests/ScorerTests.cs")]
    [InlineData("src/Api.Tests/Thing.cs")]
    [InlineData("web/src/App.test.tsx")]
    [InlineData("web/src/__tests__/App.tsx")]
    [InlineData("pkg/server_test.go")]
    [InlineData("app/test_views.py")]
    public void Gives_no_points_when_a_test_file_changes_too(string testFile)
    {
        var result = Evaluate([File("src/Api/Program.cs"), File(testFile)]);

        Assert.Equal(0, result.Points);
        Assert.Equal("1 test file changed alongside 1 source file", result.Reason);
    }

    [Fact]
    public void Gives_no_points_when_no_source_code_changes()
    {
        var result = Evaluate([File("README.md"), File("docs/setup.md"), File("appsettings.json")]);

        Assert.Equal(0, result.Points);
        Assert.Equal("No source code changed", result.Reason);
    }

    [Fact]
    public void Gives_no_points_for_only_test_changes()
    {
        Assert.Equal("No source code changed", Evaluate([File("tests/PrRadar.Tests/ScorerTests.cs")]).Reason);
    }

    [Fact]
    public void Gives_no_points_for_no_files()
    {
        var result = Evaluate([]);

        Assert.Equal(0, result.Points);
        Assert.Equal("No source code changed", result.Reason);
    }

    private static SignalResult Evaluate(IReadOnlyList<FileChange> files) =>
        TestCoverageSignal.Evaluate(files, TestPatterns, SourcePatterns, Weight);
}
