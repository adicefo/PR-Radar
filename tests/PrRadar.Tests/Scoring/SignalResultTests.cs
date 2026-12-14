using PrRadar.Core.Scoring;

namespace PrRadar.Tests.Scoring;

public sealed class SignalResultTests
{
    [Theory]
    [InlineData(0.0, 20, 0)]
    [InlineData(0.5, 20, 10)]
    [InlineData(1.0, 20, 20)]
    [InlineData(0.025, 20, 1)] // 0.5 points rounds up
    [InlineData(0.02, 20, 0)]
    [InlineData(-1.0, 20, 0)]
    [InlineData(3.0, 20, 20)]
    [InlineData(double.NaN, 20, 0)]
    [InlineData(1.0, 0, 0)]
    public void Scales_the_fraction_to_the_weight(double fraction, int weight, int expectedPoints)
    {
        var result = SignalResult.FromFraction(ScoringSignal.Size, fraction, weight, "reason");

        Assert.Equal(expectedPoints, result.Points);
        Assert.Equal(weight, result.MaxPoints);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Requires_a_reason(string reason)
    {
        Assert.Throws<ArgumentException>(() => SignalResult.FromFraction(ScoringSignal.Size, 1, 20, reason));
    }

    [Fact]
    public void Rejects_a_negative_weight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalResult.FromFraction(ScoringSignal.Size, 1, -1, "reason"));
    }
}
