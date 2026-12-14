namespace PrRadar.Core.Scoring;

/// <summary>What one signal added to a score, and why. <see cref="Reason"/> is always set, even for zero points.</summary>
public sealed record SignalResult(ScoringSignal Signal, int Points, int MaxPoints, string Reason)
{
    /// <summary>
    /// Builds a result worth <paramref name="fraction"/> (clamped to 0..1) of <paramref name="weight"/> points,
    /// rounded to the nearest whole point.
    /// </summary>
    public static SignalResult FromFraction(ScoringSignal signal, double fraction, int weight, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentOutOfRangeException.ThrowIfNegative(weight);

        var clamped = double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);
        var points = (int)Math.Round(clamped * weight, MidpointRounding.AwayFromZero);
        return new SignalResult(signal, points, weight, reason);
    }
}
