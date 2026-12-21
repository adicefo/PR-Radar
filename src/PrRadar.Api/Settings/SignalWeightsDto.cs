namespace PrRadar.Api.Settings;

/// <summary>The most points each signal can add to a score (0 to 100 each).</summary>
public sealed record SignalWeightsDto
{
    public required int Size { get; init; }

    public required int Staleness { get; init; }

    public required int RiskyFiles { get; init; }

    public required int ReviewState { get; init; }

    public required int CiStatus { get; init; }

    public required int TestCoverage { get; init; }

    public required int UnresolvedComments { get; init; }
}
