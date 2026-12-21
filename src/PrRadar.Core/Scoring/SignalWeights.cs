namespace PrRadar.Core.Scoring;

/// <summary>
/// The most points each signal can add to a score. The defaults add up to 100; if a user's weights add up to more,
/// the total score is capped at 100.
/// </summary>
public sealed record SignalWeights
{
    public int Size { get; init; } = 15;

    public int Staleness { get; init; } = 15;

    public int RiskyFiles { get; init; } = 25;

    public int ReviewState { get; init; } = 15;

    public int CiStatus { get; init; } = 15;

    public int TestCoverage { get; init; } = 5;

    public int UnresolvedComments { get; init; } = 10;

    public int For(ScoringSignal signal) => signal switch
    {
        ScoringSignal.Size => Size,
        ScoringSignal.Staleness => Staleness,
        ScoringSignal.RiskyFiles => RiskyFiles,
        ScoringSignal.ReviewState => ReviewState,
        ScoringSignal.CiStatus => CiStatus,
        ScoringSignal.TestCoverage => TestCoverage,
        ScoringSignal.UnresolvedComments => UnresolvedComments,
        _ => throw new ArgumentOutOfRangeException(nameof(signal), signal, "Unknown scoring signal."),
    };
}
