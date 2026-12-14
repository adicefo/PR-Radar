namespace PrRadar.Core.Scoring;

/// <param name="Score">0 to 100: the signals' points added up and capped at 100.</param>
/// <param name="Level">The risk band the score falls in.</param>
/// <param name="Signals">Every signal's points and reason, in a fixed order.</param>
/// <param name="FlaggedFiles">Paths that matched a risky-file pattern.</param>
public sealed record ScoreResult(
    int Score,
    RiskLevel Level,
    IReadOnlyList<SignalResult> Signals,
    IReadOnlyList<string> FlaggedFiles);
