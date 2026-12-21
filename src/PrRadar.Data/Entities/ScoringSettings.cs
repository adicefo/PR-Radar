namespace PrRadar.Data.Entities;

/// <summary>
/// One user's scoring settings: signal weights, thresholds and file patterns. A user without a row scores with
/// the defaults from <c>ScoringOptions</c>.
/// </summary>
public sealed class ScoringSettings
{
    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public int SizeWeight { get; set; }

    public int StalenessWeight { get; set; }

    public int RiskyFilesWeight { get; set; }

    public int ReviewStateWeight { get; set; }

    public int CiStatusWeight { get; set; }

    public int TestCoverageWeight { get; set; }

    public int UnresolvedCommentsWeight { get; set; }

    public int StaleAfterDays { get; set; }

    public int LargeChangeLines { get; set; }

    public int LargeChangeFiles { get; set; }

    public int MediumRiskThreshold { get; set; }

    public int HighRiskThreshold { get; set; }

    public List<string> RiskyFilePatterns { get; set; } = [];

    public List<string> TestFilePatterns { get; set; } = [];

    public List<string> SourceFilePatterns { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}
