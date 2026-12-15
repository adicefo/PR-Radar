using PrRadar.Core.Scoring;

namespace PrRadar.Api.Pulls;

/// <summary>What one scoring signal added to a score, and why. <see cref="Reason"/> is always set.</summary>
public sealed record SignalResponse(ScoringSignal Signal, int Points, int MaxPoints, string Reason);
