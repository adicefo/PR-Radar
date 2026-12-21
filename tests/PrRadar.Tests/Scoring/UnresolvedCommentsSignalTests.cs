using PrRadar.Core.Scoring;
using PrRadar.Core.Scoring.Signals;

namespace PrRadar.Tests.Scoring;

public sealed class UnresolvedCommentsSignalTests
{
    [Theory]
    [InlineData(0, 0, "No unresolved comments")]
    [InlineData(1, 5, "1 unresolved comment")]
    [InlineData(2, 8, "2 unresolved comments")]
    [InlineData(3, 10, "3 unresolved comments")]
    [InlineData(1200, 10, "1,200 unresolved comments")]
    public void Gives_more_points_for_more_threads_up_to_three(int threads, int points, string reason)
    {
        Assert.Equal(
            new SignalResult(ScoringSignal.UnresolvedComments, points, 10, reason),
            UnresolvedCommentsSignal.Evaluate(threads, 10));
    }

    [Fact]
    public void Gives_no_points_when_threads_have_not_been_counted()
    {
        Assert.Equal(
            new SignalResult(ScoringSignal.UnresolvedComments, 0, 10, "Comments not checked yet"),
            UnresolvedCommentsSignal.Evaluate(null, 10));
    }

    [Fact]
    public void Gives_no_points_but_still_a_reason_when_the_weight_is_zero()
    {
        var result = UnresolvedCommentsSignal.Evaluate(5, 0);

        Assert.Equal((0, "5 unresolved comments"), (result.Points, result.Reason));
    }
}
