using Microsoft.EntityFrameworkCore;
using Npgsql;
using PrRadar.Core.Scoring;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Settings;

/// <summary>
/// Reads and saves each user's scoring settings. A user who never saved any scores with
/// <see cref="ScoringOptions.Default"/>.
/// </summary>
public sealed class ScoringSettingsService(
    PrRadarDbContext db,
    TimeProvider timeProvider,
    ILogger<ScoringSettingsService> logger)
{
    /// <summary>Most patterns one list may hold. Every pattern is checked against every changed file.</summary>
    public const int MaxPatternsPerList = 100;

    public const int MaxPatternLength = 200;

    /// <summary>Most points all signal weights may add up to, the same as the highest possible score.</summary>
    public const int MaxWeightTotal = 100;

    /// <summary>The settings every user starts with, as <c>GET /api/settings/defaults</c> returns them.</summary>
    public static ScoringSettingsDto DefaultSettings { get; } = ToDto(ScoringOptions.Default);

    /// <summary>The user's settings, or the defaults when they have none or the stored ones are no longer valid.</summary>
    public async Task<ScoringOptions> GetOptionsAsync(int userId, CancellationToken cancellationToken)
    {
        var row = await db.ScoringSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (row is null)
        {
            return ScoringOptions.Default;
        }

        var options = ToOptions(row);
        if (options.Validate().Count > 0)
        {
            // Only possible if validation got stricter after the row was saved. Scoring with defaults beats failing
            // every request; the settings page shows the defaults, and saving there replaces the row.
            logger.LogWarning("Stored scoring settings of user {UserId} are invalid; using the defaults", userId);
            return ScoringOptions.Default;
        }

        return options;
    }

    /// <summary>Saves the user's settings, replacing any they had. The options must be valid.</summary>
    public async Task SaveAsync(int userId, ScoringOptions options, CancellationToken cancellationToken)
    {
        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException($"Invalid scoring options: {string.Join(" ", errors)}", nameof(options));
        }

        try
        {
            await UpsertAsync(userId, options, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two first saves raced (a double-click) and the other one inserted the row: update it instead.
            db.ChangeTracker.Clear();
            await UpsertAsync(userId, options, cancellationToken);
        }
    }

    /// <summary>
    /// Checks settings sent by a client: limits on the pattern lists, then <see cref="ScoringOptions.Validate"/>.
    /// Returns a message for every problem, or an empty list when <see cref="ToOptions(ScoringSettingsDto)"/> may be
    /// called.
    /// </summary>
    public static IReadOnlyList<string> Validate(ScoringSettingsDto settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var errors = new List<string>();
        if (settings.Weights is null)
        {
            errors.Add("Weights must not be null.");
        }

        AddPatternLimitErrors(errors, nameof(settings.RiskyFilePatterns), settings.RiskyFilePatterns);
        AddPatternLimitErrors(errors, nameof(settings.TestFilePatterns), settings.TestFilePatterns);
        AddPatternLimitErrors(errors, nameof(settings.SourceFilePatterns), settings.SourceFilePatterns);

        if (errors.Count > 0)
        {
            return errors;
        }

        var options = ToOptions(settings);
        errors.AddRange(options.Validate());

        // Checked here, on save, and not in ScoringOptions.Validate: settings saved before this rule existed stay
        // valid for scoring (the scorer caps scores at 100) instead of silently falling back to the defaults.
        var weights = options.Weights;
        long[] all = [weights.Size, weights.Staleness, weights.RiskyFiles, weights.ReviewState, weights.CiStatus, weights.TestCoverage, weights.UnresolvedComments];
        var total = all.Sum();
        if (all.All(weight => weight is >= 0 and <= 100) && total > MaxWeightTotal)
        {
            errors.Add($"Weights must add up to at most {MaxWeightTotal} points (they add up to {total}).");
        }

        return errors;
    }

    public static ScoringOptions ToOptions(ScoringSettingsDto settings) => new()
    {
        Weights = new SignalWeights
        {
            Size = settings.Weights.Size,
            Staleness = settings.Weights.Staleness,
            RiskyFiles = settings.Weights.RiskyFiles,
            ReviewState = settings.Weights.ReviewState,
            CiStatus = settings.Weights.CiStatus,
            TestCoverage = settings.Weights.TestCoverage,
            UnresolvedComments = settings.Weights.UnresolvedComments,
        },
        RiskyFilePatterns = Clean(settings.RiskyFilePatterns),
        TestFilePatterns = Clean(settings.TestFilePatterns),
        SourceFilePatterns = Clean(settings.SourceFilePatterns),
        StaleAfterDays = settings.StaleAfterDays,
        LargeChangeLines = settings.LargeChangeLines,
        LargeChangeFiles = settings.LargeChangeFiles,
        MediumRiskThreshold = settings.MediumRiskThreshold,
        HighRiskThreshold = settings.HighRiskThreshold,
    };

    public static ScoringSettingsDto ToDto(ScoringOptions options) => new()
    {
        Weights = new SignalWeightsDto
        {
            Size = options.Weights.Size,
            Staleness = options.Weights.Staleness,
            RiskyFiles = options.Weights.RiskyFiles,
            ReviewState = options.Weights.ReviewState,
            CiStatus = options.Weights.CiStatus,
            TestCoverage = options.Weights.TestCoverage,
            UnresolvedComments = options.Weights.UnresolvedComments,
        },
        RiskyFilePatterns = options.RiskyFilePatterns,
        TestFilePatterns = options.TestFilePatterns,
        SourceFilePatterns = options.SourceFilePatterns,
        StaleAfterDays = options.StaleAfterDays,
        LargeChangeLines = options.LargeChangeLines,
        LargeChangeFiles = options.LargeChangeFiles,
        MediumRiskThreshold = options.MediumRiskThreshold,
        HighRiskThreshold = options.HighRiskThreshold,
    };

    private async Task UpsertAsync(int userId, ScoringOptions options, CancellationToken cancellationToken)
    {
        var row = await db.ScoringSettings.SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (row is null)
        {
            row = new ScoringSettings { UserId = userId };
            db.ScoringSettings.Add(row);
        }

        row.SizeWeight = options.Weights.Size;
        row.StalenessWeight = options.Weights.Staleness;
        row.RiskyFilesWeight = options.Weights.RiskyFiles;
        row.ReviewStateWeight = options.Weights.ReviewState;
        row.CiStatusWeight = options.Weights.CiStatus;
        row.TestCoverageWeight = options.Weights.TestCoverage;
        row.UnresolvedCommentsWeight = options.Weights.UnresolvedComments;
        row.StaleAfterDays = options.StaleAfterDays;
        row.LargeChangeLines = options.LargeChangeLines;
        row.LargeChangeFiles = options.LargeChangeFiles;
        row.MediumRiskThreshold = options.MediumRiskThreshold;
        row.HighRiskThreshold = options.HighRiskThreshold;
        row.RiskyFilePatterns = [.. options.RiskyFilePatterns];
        row.TestFilePatterns = [.. options.TestFilePatterns];
        row.SourceFilePatterns = [.. options.SourceFilePatterns];
        row.UpdatedAt = timeProvider.GetUtcNow();

        await db.SaveChangesAsync(cancellationToken);
    }

    private static ScoringOptions ToOptions(ScoringSettings row) => new()
    {
        Weights = new SignalWeights
        {
            Size = row.SizeWeight,
            Staleness = row.StalenessWeight,
            RiskyFiles = row.RiskyFilesWeight,
            ReviewState = row.ReviewStateWeight,
            CiStatus = row.CiStatusWeight,
            TestCoverage = row.TestCoverageWeight,
            UnresolvedComments = row.UnresolvedCommentsWeight,
        },
        RiskyFilePatterns = row.RiskyFilePatterns,
        TestFilePatterns = row.TestFilePatterns,
        SourceFilePatterns = row.SourceFilePatterns,
        StaleAfterDays = row.StaleAfterDays,
        LargeChangeLines = row.LargeChangeLines,
        LargeChangeFiles = row.LargeChangeFiles,
        MediumRiskThreshold = row.MediumRiskThreshold,
        HighRiskThreshold = row.HighRiskThreshold,
    };

    /// <summary>Trims each pattern. A null entry becomes blank, which validation then reports.</summary>
    private static List<string> Clean(IReadOnlyList<string> patterns) =>
        patterns.Select(p => p?.Trim() ?? string.Empty).ToList();

    private static void AddPatternLimitErrors(List<string> errors, string name, IReadOnlyList<string>? patterns)
    {
        if (patterns is null)
        {
            errors.Add($"{name} must not be null.");
            return;
        }

        if (patterns.Count > MaxPatternsPerList)
        {
            errors.Add($"{name} may hold at most {MaxPatternsPerList} patterns (had {patterns.Count}).");
        }

        if (patterns.Any(p => p?.Length > MaxPatternLength))
        {
            errors.Add($"{name} patterns must be at most {MaxPatternLength} characters long.");
        }
    }
}
