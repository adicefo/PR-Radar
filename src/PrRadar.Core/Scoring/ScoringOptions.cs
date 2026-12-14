namespace PrRadar.Core.Scoring;

/// <summary>
/// Everything a user can tune about scoring. The defaults here are only the starting values: the API loads the
/// user's saved settings and passes them in.
/// </summary>
public sealed record ScoringOptions
{
    public static readonly IReadOnlyList<string> DefaultRiskyFilePatterns =
    [
        "Migrations/",
        "auth/",
        "*.sql",
        ".github/workflows/**",
        "Dockerfile",
        "docker-compose*.yml",
        "*.csproj",
        "*.props",
        "package.json",
        "package-lock.json",
        "pnpm-lock.yaml",
        "yarn.lock",
        "*.lock",
    ];

    public static readonly IReadOnlyList<string> DefaultTestFilePatterns =
    [
        "test/",
        "tests/",
        "__tests__/",
        "*.Tests/",
        "*Tests.cs",
        "*Test.cs",
        "*.test.*",
        "*.spec.*",
        "*_test.*",
        "test_*.py",
    ];

    public static readonly IReadOnlyList<string> DefaultSourceFilePatterns =
    [
        "*.cs", "*.fs", "*.vb",
        "*.ts", "*.tsx", "*.js", "*.jsx", "*.mjs", "*.cjs",
        "*.py", "*.go", "*.java", "*.kt", "*.rb", "*.rs", "*.php", "*.swift", "*.scala",
        "*.c", "*.cpp", "*.h", "*.hpp",
    ];

    public static ScoringOptions Default { get; } = new();

    public SignalWeights Weights { get; init; } = new();

    /// <summary>Changes to files matching these patterns need extra care. See <see cref="GlobPattern"/>.</summary>
    public IReadOnlyList<string> RiskyFilePatterns { get; init; } = DefaultRiskyFilePatterns;

    /// <summary>Files that count as tests for the test coverage hint.</summary>
    public IReadOnlyList<string> TestFilePatterns { get; init; } = DefaultTestFilePatterns;

    /// <summary>Files that count as source code for the test coverage hint (tests excluded).</summary>
    public IReadOnlyList<string> SourceFilePatterns { get; init; } = DefaultSourceFilePatterns;

    /// <summary>Days without activity, or waiting for a first review, before a pull request counts as stale.</summary>
    public int StaleAfterDays { get; init; } = 7;

    /// <summary>Lines changed (added plus deleted) at which the size signal gives full points.</summary>
    public int LargeChangeLines { get; init; } = 1000;

    /// <summary>Files changed at which the size signal gives full points.</summary>
    public int LargeChangeFiles { get; init; } = 40;

    /// <summary>Scores at or above this are <see cref="RiskLevel.Medium"/>.</summary>
    public int MediumRiskThreshold { get; init; } = 30;

    /// <summary>Scores at or above this are <see cref="RiskLevel.High"/>.</summary>
    public int HighRiskThreshold { get; init; } = 60;

    /// <summary>Returns a message for every invalid setting, or an empty list when the options are usable.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        foreach (var signal in Enum.GetValues<ScoringSignal>())
        {
            var weight = Weights.For(signal);
            if (weight is < 0 or > 100)
            {
                errors.Add($"The {signal} weight must be between 0 and 100 (was {weight}).");
            }
        }

        if (StaleAfterDays < 1)
        {
            errors.Add("StaleAfterDays must be at least 1.");
        }

        if (LargeChangeLines < 1)
        {
            errors.Add("LargeChangeLines must be at least 1.");
        }

        if (LargeChangeFiles < 1)
        {
            errors.Add("LargeChangeFiles must be at least 1.");
        }

        if (MediumRiskThreshold is < 0 or > 100 || HighRiskThreshold is < 0 or > 100)
        {
            errors.Add("Risk thresholds must be between 0 and 100.");
        }
        else if (MediumRiskThreshold > HighRiskThreshold)
        {
            errors.Add("MediumRiskThreshold must not be higher than HighRiskThreshold.");
        }

        AddPatternErrors(errors, nameof(RiskyFilePatterns), RiskyFilePatterns);
        AddPatternErrors(errors, nameof(TestFilePatterns), TestFilePatterns);
        AddPatternErrors(errors, nameof(SourceFilePatterns), SourceFilePatterns);

        return errors;
    }

    private static void AddPatternErrors(List<string> errors, string name, IReadOnlyList<string>? patterns)
    {
        if (patterns is null)
        {
            errors.Add($"{name} must not be null.");
        }
        else if (patterns.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add($"{name} must not contain blank patterns.");
        }
    }
}
