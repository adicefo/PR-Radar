using PrRadar.Core.Scoring;

namespace PrRadar.Tests.Scoring;

public sealed class GlobPatternTests
{
    [Theory]
    [InlineData("*.csproj", "PrRadar.Api.csproj")]
    [InlineData("*.csproj", "src/PrRadar.Api/PrRadar.Api.csproj")]
    [InlineData("Migrations/", "Migrations/0001_Init.cs")]
    [InlineData("Migrations/", "src/PrRadar.Data/Migrations/0001_Init.cs")]
    [InlineData("Migrations/", "src/Data/migrations/deep/nested/file.sql")]
    [InlineData(".github/workflows/**", ".github/workflows/ci.yml")]
    [InlineData("**/auth/**", "auth/login.ts")]
    [InlineData("**/auth/**", "src/server/auth/login.ts")]
    [InlineData("src/*.ts", "src/index.ts")]
    [InlineData("docker-compose*.yml", "docker-compose.override.yml")]
    [InlineData("file?.txt", "file1.txt")]
    [InlineData("/Dockerfile", "Dockerfile")]
    [InlineData("*.CSPROJ", "app.csproj")]
    public void Matches(string pattern, string path)
    {
        Assert.True(new GlobPattern(pattern).IsMatch(path));
    }

    [Theory]
    [InlineData("*.csproj", "PrRadar.Api.csproj.user")]
    [InlineData("Migrations/", "src/MigrationsHelper.cs")]
    [InlineData("Migrations/", "Migrations")]
    [InlineData(".github/workflows/**", "docs/.github/workflows/ci.yml")]
    [InlineData("src/*.ts", "src/lib/index.ts")]
    [InlineData("/Dockerfile", "build/Dockerfile")]
    [InlineData("file?.txt", "file12.txt")]
    [InlineData("a.b", "aXb")]
    public void Does_not_match(string pattern, string path)
    {
        Assert.False(new GlobPattern(pattern).IsMatch(path));
    }

    [Fact]
    public void Normalizes_backslashes_and_a_leading_slash_in_the_path()
    {
        var pattern = new GlobPattern("Migrations/");

        Assert.True(pattern.IsMatch(@"src\Data\Migrations\Init.cs"));
        Assert.True(pattern.IsMatch("/Migrations/Init.cs"));
    }

    [Fact]
    public void Does_not_match_an_empty_path()
    {
        Assert.False(new GlobPattern("*.cs").IsMatch(string.Empty));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_a_blank_pattern(string pattern)
    {
        Assert.Throws<ArgumentException>(() => new GlobPattern(pattern));
    }

    [Fact]
    public void Keeps_the_pattern_as_written()
    {
        Assert.Equal("Migrations/", new GlobPattern("Migrations/").Pattern);
    }
}
