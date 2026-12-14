using PrRadar.Core.Scoring;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class RiskyFilesSignalTests
{
    private static readonly GlobPattern[] Patterns = [new("Migrations/"), new("*.csproj"), new(".github/workflows/**")];

    [Fact]
    public void Finds_each_matching_file_with_the_first_pattern_it_matched()
    {
        var files = new[]
        {
            File("src/Data/Migrations/0001_Init.cs"),
            File("src/Data/Migrations/Data.csproj"), // matches both; the first pattern wins
            File("src/Api/Program.cs"),
        };

        var matches = RiskyFilesSignal.FindMatches(files, Patterns);

        Assert.Equal(
            [
                new RiskyFileMatch("src/Data/Migrations/0001_Init.cs", "Migrations/"),
                new RiskyFileMatch("src/Data/Migrations/Data.csproj", "Migrations/"),
            ],
            matches);
    }

    [Fact]
    public void Gives_half_the_weight_for_one_kind_of_risky_file()
    {
        var matches = RiskyFilesSignal.FindMatches(
            [File("Migrations/0001_Init.cs"), File("Migrations/0002_Users.cs")],
            Patterns);

        var result = RiskyFilesSignal.Evaluate(matches, weight: 25);

        Assert.Equal(13, result.Points); // 12.5 rounds up
        Assert.Equal(25, result.MaxPoints);
        Assert.Equal("Touches risky files: Migrations/ (2 files)", result.Reason);
    }

    [Fact]
    public void Gives_the_full_weight_for_two_kinds_of_risky_file()
    {
        var matches = RiskyFilesSignal.FindMatches(
            [File("Migrations/0001_Init.cs"), File("src/App.csproj"), File(".github/workflows/ci.yml")],
            Patterns);

        var result = RiskyFilesSignal.Evaluate(matches, weight: 25);

        Assert.Equal(25, result.Points);
        Assert.Equal(
            "Touches risky files: Migrations/ (1 file), *.csproj (1 file), .github/workflows/** (1 file)",
            result.Reason);
    }

    [Fact]
    public void Gives_no_points_when_nothing_matches()
    {
        var matches = RiskyFilesSignal.FindMatches([File("src/Api/Program.cs")], Patterns);

        var result = RiskyFilesSignal.Evaluate(matches, weight: 25);

        Assert.Empty(matches);
        Assert.Equal(0, result.Points);
        Assert.Equal("No risky files touched", result.Reason);
    }

    [Fact]
    public void Finds_nothing_with_no_files_or_no_patterns()
    {
        Assert.Empty(RiskyFilesSignal.FindMatches([], Patterns));
        Assert.Empty(RiskyFilesSignal.FindMatches([File("Migrations/0001_Init.cs")], []));
    }
}
