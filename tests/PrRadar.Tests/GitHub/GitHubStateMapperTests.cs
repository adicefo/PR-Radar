using PrRadar.Api.GitHub;
using PrRadar.Core.Models;

namespace PrRadar.Tests.GitHub;

public sealed class GitHubStateMapperTests
{
    [Theory]
    [InlineData("APPROVED", ReviewState.Approved)]
    [InlineData("CHANGES_REQUESTED", ReviewState.ChangesRequested)]
    [InlineData("COMMENTED", ReviewState.Commented)]
    [InlineData("DISMISSED", ReviewState.Dismissed)]
    [InlineData("approved", ReviewState.Approved)]
    [InlineData("changes requested", ReviewState.ChangesRequested)]
    public void Maps_review_states(string state, ReviewState expected)
    {
        Assert.Equal(expected, GitHubStateMapper.ToReviewState(state));
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("SOMETHING_NEW")]
    public void Ignores_pending_and_unknown_review_states(string? state)
    {
        Assert.Null(GitHubStateMapper.ToReviewState(state));
    }

    [Theory]
    [InlineData("completed", "success", CheckOutcome.Passed)]
    [InlineData("completed", "failure", CheckOutcome.Failed)]
    [InlineData("completed", "timed_out", CheckOutcome.Failed)]
    [InlineData("completed", "cancelled", CheckOutcome.Failed)]
    [InlineData("completed", "action_required", CheckOutcome.Failed)]
    [InlineData("completed", "startup_failure", CheckOutcome.Failed)]
    [InlineData("completed", "neutral", CheckOutcome.Skipped)]
    [InlineData("completed", "skipped", CheckOutcome.Skipped)]
    [InlineData("completed", "stale", CheckOutcome.Skipped)]
    [InlineData("completed", null, CheckOutcome.Failed)]
    [InlineData("queued", null, CheckOutcome.Pending)]
    [InlineData("in_progress", null, CheckOutcome.Pending)]
    [InlineData("waiting", null, CheckOutcome.Pending)]
    [InlineData(null, null, CheckOutcome.Pending)]
    public void Maps_check_runs(string? status, string? conclusion, CheckOutcome expected)
    {
        Assert.Equal(expected, GitHubStateMapper.ToCheckOutcome(status, conclusion));
    }

    [Theory]
    [InlineData("success", CheckOutcome.Passed)]
    [InlineData("pending", CheckOutcome.Pending)]
    [InlineData("failure", CheckOutcome.Failed)]
    [InlineData("error", CheckOutcome.Failed)]
    public void Maps_commit_statuses(string state, CheckOutcome expected)
    {
        Assert.Equal(expected, GitHubStateMapper.ToCheckOutcome(state));
    }

    [Theory]
    [InlineData("failure", null, "Failed")]
    [InlineData("failure", "3 tests failed", "Failed: 3 tests failed")]
    [InlineData("timed_out", " ", "Timed out")]
    [InlineData("cancelled", null, "Cancelled")]
    [InlineData("action_required", null, "Action required")]
    [InlineData("startup_failure", null, "Failed to start")]
    [InlineData("something_new", null, "Failed")]
    [InlineData(null, "a\r\n  b\0c", "Failed: a b c")]
    public void Explains_why_a_check_run_failed(string? conclusion, string? title, string expected)
    {
        Assert.Equal(expected, GitHubStateMapper.ToFailureReason(conclusion, title));
    }

    [Theory]
    [InlineData("Coverage dropped to 71%", "Coverage dropped to 71%")]
    [InlineData("", "Failed")]
    [InlineData(null, "Failed")]
    public void Explains_why_a_commit_status_failed(string? description, string expected)
    {
        Assert.Equal(expected, GitHubStateMapper.ToFailureReason(description));
    }

    [Fact]
    public void Cuts_long_failure_reasons_without_splitting_an_emoji()
    {
        var emoji = char.ConvertFromUtf32(0x1F600);

        Assert.Equal(200, GitHubStateMapper.ToFailureReason(new string('x', 200)).Length);
        Assert.Equal(new string('x', 199) + "…", GitHubStateMapper.ToFailureReason(new string('x', 201)));
        Assert.Equal(new string('x', 198) + "…", GitHubStateMapper.ToFailureReason(new string('x', 198) + emoji + emoji));
    }
}
