namespace PrRadar.Api.Settings;

/// <summary>
/// A user's scoring settings, as read by <c>GET /api/settings</c> and written whole by <c>PUT /api/settings</c>.
/// Every property is required in a PUT, so a forgotten field can never silently become 0.
/// </summary>
public sealed record ScoringSettingsDto
{
    public required SignalWeightsDto Weights { get; init; }

    public required IReadOnlyList<string> RiskyFilePatterns { get; init; }

    public required IReadOnlyList<string> TestFilePatterns { get; init; }

    public required IReadOnlyList<string> SourceFilePatterns { get; init; }

    public required int StaleAfterDays { get; init; }

    public required int LargeChangeLines { get; init; }

    public required int LargeChangeFiles { get; init; }

    public required int MediumRiskThreshold { get; init; }

    public required int HighRiskThreshold { get; init; }
}
