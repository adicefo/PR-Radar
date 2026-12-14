using PrRadar.Core.Models;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class CiStatusSignalTests
{
    private const int Weight = 15;

    [Fact]
    public void Gives_the_full_weight_when_any_check_fails()
    {
        var checks = new[]
        {
            Check("build", CheckOutcome.Failed),
            Check("lint", CheckOutcome.Failed),
            Check("test", CheckOutcome.Pending),
            Check("deploy", CheckOutcome.Passed),
        };

        var result = CiStatusSignal.Evaluate(checks, Weight);

        Assert.Equal(15, result.Points);
        Assert.Equal(15, result.MaxPoints);
        Assert.Equal("2 checks failing: build, lint", result.Reason);
    }

    [Fact]
    public void Counts_failing_checks_with_the_same_name_once()
    {
        // GitHub can report the same check as both a check run and a commit status.
        var checks = new[] { Check("build", CheckOutcome.Failed), Check("build", CheckOutcome.Failed) };

        Assert.Equal("1 check failing: build", CiStatusSignal.Evaluate(checks, Weight).Reason);
    }

    [Fact]
    public void Uses_the_worst_outcome_for_checks_with_the_same_name()
    {
        var checks = new[] { Check("build", CheckOutcome.Passed), Check("build", CheckOutcome.Pending) };

        Assert.Equal("1 check still running", CiStatusSignal.Evaluate(checks, Weight).Reason);
    }

    [Fact]
    public void Gives_a_quarter_of_the_weight_while_checks_run()
    {
        var result = CiStatusSignal.Evaluate(
            [Check("build", CheckOutcome.Pending), Check("lint", CheckOutcome.Passed)],
            Weight);

        Assert.Equal(4, result.Points);
        Assert.Equal("1 check still running", result.Reason);
    }

    [Fact]
    public void Gives_no_points_when_all_checks_pass()
    {
        var result = CiStatusSignal.Evaluate(
            [Check("build", CheckOutcome.Passed), Check("lint", CheckOutcome.Passed)],
            Weight);

        Assert.Equal(0, result.Points);
        Assert.Equal("All 2 checks passing", result.Reason);
    }

    [Fact]
    public void Mentions_skipped_checks_next_to_passing_ones()
    {
        var result = CiStatusSignal.Evaluate(
            [Check("build", CheckOutcome.Passed), Check("deploy", CheckOutcome.Skipped)],
            Weight);

        Assert.Equal(0, result.Points);
        Assert.Equal("1 check passing, 1 skipped", result.Reason);
    }

    [Fact]
    public void Treats_only_skipped_checks_like_missing_checks()
    {
        var result = CiStatusSignal.Evaluate([Check("deploy", CheckOutcome.Skipped)], Weight);

        Assert.Equal(8, result.Points);
        Assert.Equal("All 1 check skipped", result.Reason);
    }

    [Fact]
    public void Gives_half_the_weight_when_there_are_no_checks()
    {
        var result = CiStatusSignal.Evaluate([], Weight);

        Assert.Equal(8, result.Points);
        Assert.Equal("No CI checks reported", result.Reason);
    }
}
