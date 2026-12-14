namespace PrRadar.Core.Scoring.Signals;

/// <summary>A changed file and the first risky-file pattern it matched.</summary>
public sealed record RiskyFileMatch(string Path, string Pattern);
