using PrRadar.Core.Models;
using PrRadar.Core.Scoring;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class StalenessSignalTests
{
    private static readonly ScoringOptions Options = new()
    {
        Weights = new SignalWeights { Staleness = 20 },
        StaleAfterDays = 7,
    };

    [Fact]
    public void Gives_no_points_for_a_pull_request_active_today()
    {
        var pr = Create(createdAt: Now.AddHours(-3));

        var result = StalenessSignal.Evaluate(pr, Options, Now);

        Assert.Equal(0, result.Points);
        Assert.Equal(20, result.MaxPoints);
        Assert.Equal("Active in the last day", result.Reason);
    }

    [Fact]
    public void Gives_half_the_weight_at_the_stale_threshold()
    {
        var pr = Create(createdAt: Now.AddDays(-7), reviews: [Review("bob", ReviewState.Commented, minutesAgo: 60 * 24 * 7)]);

        var result = StalenessSignal.Evaluate(pr, Options, Now);

        Assert.Equal(10, result.Points);
        Assert.Equal("No activity for 7 days", result.Reason);
    }

    [Fact]
    public void Gives_full_weight_at_twice_the_threshold_and_caps_beyond_it()
    {
        var reviewed = new[] { Review("bob", ReviewState.Approved, minutesAgo: 60 * 24 * 100) };

        Assert.Equal(20, StalenessSignal.Evaluate(Create(createdAt: Now.AddDays(-14), reviews: reviewed), Options, Now).Points);
        Assert.Equal(20, StalenessSignal.Evaluate(Create(createdAt: Now.AddDays(-100), reviews: reviewed), Options, Now).Points);
    }

    [Fact]
    public void Counts_whole_days_only()
    {
        var pr = Create(createdAt: Now.AddDays(-1).AddMinutes(1), reviews: [Review("bob", ReviewState.Approved)]);

        Assert.Equal("Active in the last day", StalenessSignal.Evaluate(pr, Options, Now).Reason);
    }

    [Fact]
    public void Counts_time_waiting_for_a_first_review_even_when_the_author_keeps_pushing()
    {
        var pr = Create(createdAt: Now.AddDays(-10), updatedAt: Now.AddHours(-1));

        var result = StalenessSignal.Evaluate(pr, Options, Now);

        Assert.Equal(14, result.Points); // 10 / 14 of 20, rounded
        Assert.Equal("Waiting 10 days for a first review", result.Reason);
    }

    [Fact]
    public void Mentions_both_waiting_and_inactivity()
    {
        var pr = Create(createdAt: Now.AddDays(-10), updatedAt: Now.AddDays(-3));

        Assert.Equal(
            "Waiting 10 days for a first review, no activity for 3 days",
            StalenessSignal.Evaluate(pr, Options, Now).Reason);
    }

    [Fact]
    public void The_authors_own_review_does_not_count_as_a_first_review()
    {
        var pr = Create(createdAt: Now.AddDays(-3), reviews: [Review("Author", ReviewState.Commented)]);

        Assert.StartsWith("Waiting 3 days", StalenessSignal.Evaluate(pr, Options, Now).Reason);
    }

    [Fact]
    public void Drafts_are_not_waiting_for_review()
    {
        var pr = Create(isDraft: true, createdAt: Now.AddDays(-10), updatedAt: Now.AddDays(-2));

        var result = StalenessSignal.Evaluate(pr, Options, Now);

        Assert.Equal(3, result.Points); // only the 2 idle days count: 2 / 14 of 20
        Assert.Equal("No activity for 2 days", result.Reason);
    }

    [Fact]
    public void Treats_timestamps_in_the_future_as_now()
    {
        var pr = Create(createdAt: Now.AddDays(1));

        var result = StalenessSignal.Evaluate(pr, Options, Now);

        Assert.Equal(0, result.Points);
        Assert.Equal("Active in the last day", result.Reason);
    }

    [Fact]
    public void Uses_singular_for_one_day()
    {
        var pr = Create(createdAt: Now.AddDays(-1), reviews: [Review("bob", ReviewState.Approved)]);

        Assert.Equal("No activity for 1 day", StalenessSignal.Evaluate(pr, Options, Now).Reason);
    }
}
