namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Comments nobody has dealt with (unresolved review threads and conversation comments that are not hidden): one
/// gives half the weight, two three quarters, and three or more the full weight. An unknown count (not fetched yet) gives nothing, because it is not evidence of a problem.
/// </summary>
public static class UnresolvedCommentsSignal
{
    /// <param name="unresolvedThreads">Open comments, or null when they have not been counted yet.</param>
    public static SignalResult Evaluate(int? unresolvedThreads, int weight)
    {
        if (unresolvedThreads is not { } count)
        {
            return Result(0, "Comments not checked yet");
        }

        if (count <= 0)
        {
            return Result(0, "No unresolved comments");
        }

        var fraction = count switch
        {
            1 => 0.5,
            2 => 0.75,
            _ => 1,
        };
        return Result(fraction, Plural.Of(count, "unresolved comment"));

        SignalResult Result(double share, string reason) =>
            SignalResult.FromFraction(ScoringSignal.UnresolvedComments, share, weight, reason);
    }
}
