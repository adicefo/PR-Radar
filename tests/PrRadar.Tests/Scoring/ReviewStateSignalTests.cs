using PrRadar.Core.Models;
using PrRadar.Core.Scoring.Signals;
using static PrRadar.Tests.Scoring.TestPullRequests;

namespace PrRadar.Tests.Scoring;

public sealed class ReviewStateSignalTests
{
    private const int Weight = 15;

    [Fact]
    public void Gives_the_full_weight_when_nobody_is_reviewing()
    {
        var result = ReviewStateSignal.Evaluate(Create(), Weight);

        Assert.Equal(15, result.Points);
        Assert.Equal(15, result.MaxPoints);
        Assert.Equal("No reviewer assigned", result.Reason);
    }

    [Fact]
    public void Gives_half_the_weight_while_waiting_on_requested_reviewers()
    {
        var result = ReviewStateSignal.Evaluate(Create(requestedReviewers: ["bob", "acme/backend"]), Weight);

        Assert.Equal(8, result.Points);
        Assert.Equal("Waiting on review from bob, acme/backend", result.Reason);
    }

    [Fact]
    public void Gives_half_the_weight_when_there_are_only_comments()
    {
        var result = ReviewStateSignal.Evaluate(Create(reviews: [Review("carol", ReviewState.Commented)]), Weight);

        Assert.Equal(8, result.Points);
        Assert.Equal("Commented on by carol, not approved yet", result.Reason);
    }

    [Fact]
    public void Gives_no_points_when_approved()
    {
        var result = ReviewStateSignal.Evaluate(Create(reviews: [Review("bob", ReviewState.Approved)]), Weight);

        Assert.Equal(0, result.Points);
        Assert.Equal("Approved by bob", result.Reason);
    }

    [Fact]
    public void A_change_request_outweighs_another_reviewers_approval()
    {
        var pr = Create(reviews: [Review("bob", ReviewState.Approved), Review("carol", ReviewState.ChangesRequested)]);

        var result = ReviewStateSignal.Evaluate(pr, Weight);

        Assert.Equal(11, result.Points);
        Assert.Equal("Changes requested by carol", result.Reason);
    }

    [Fact]
    public void A_later_approval_replaces_the_same_reviewers_change_request()
    {
        var pr = Create(reviews:
        [
            Review("bob", ReviewState.ChangesRequested, minutesAgo: 120),
            Review("bob", ReviewState.Approved, minutesAgo: 30),
        ]);

        Assert.Equal("Approved by bob", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }

    [Fact]
    public void A_later_comment_does_not_cancel_an_approval()
    {
        var pr = Create(reviews:
        [
            Review("bob", ReviewState.Approved, minutesAgo: 120),
            Review("bob", ReviewState.Commented, minutesAgo: 30),
        ]);

        Assert.Equal("Approved by bob", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }

    [Fact]
    public void A_dismissal_cancels_a_change_request()
    {
        var pr = Create(reviews:
        [
            Review("bob", ReviewState.ChangesRequested, minutesAgo: 120),
            Review("bob", ReviewState.Dismissed, minutesAgo: 30),
        ]);

        Assert.Equal("Commented on by bob, not approved yet", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }

    [Fact]
    public void Uses_submission_time_not_list_order()
    {
        var pr = Create(reviews:
        [
            Review("bob", ReviewState.Approved, minutesAgo: 30),
            Review("bob", ReviewState.ChangesRequested, minutesAgo: 120),
        ]);

        Assert.Equal("Approved by bob", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }

    [Fact]
    public void Ignores_the_authors_own_reviews()
    {
        var pr = Create(reviews: [Review("AUTHOR", ReviewState.Approved)]);

        Assert.Equal("No reviewer assigned", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }

    [Fact]
    public void Gives_no_points_for_a_draft()
    {
        var result = ReviewStateSignal.Evaluate(Create(isDraft: true), Weight);

        Assert.Equal(0, result.Points);
        Assert.Equal("Draft: not ready for review", result.Reason);
    }

    [Fact]
    public void Shortens_long_reviewer_lists()
    {
        var pr = Create(requestedReviewers: ["a", "b", "c", "d", "e"]);

        Assert.Equal("Waiting on review from a, b, c and 2 more", ReviewStateSignal.Evaluate(pr, Weight).Reason);
    }
}
