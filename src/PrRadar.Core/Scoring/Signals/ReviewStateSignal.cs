using PrRadar.Core.Models;

namespace PrRadar.Core.Scoring.Signals;

/// <summary>
/// Looks at each reviewer's latest decision, the way GitHub does: a later approval replaces an earlier change
/// request, a dismissal cancels it, and plain comments do not change it. The author's own reviews are ignored.
/// <list type="table">
/// <item><term>Draft</term><description>0 (not ready for review)</description></item>
/// <item><term>Approved, no outstanding change request</term><description>0</description></item>
/// <item><term>Reviewers requested, or only comments so far</term><description>half the weight</description></item>
/// <item><term>Changes requested</term><description>three quarters of the weight</description></item>
/// <item><term>No reviewer at all</term><description>the full weight</description></item>
/// </list>
/// </summary>
public static class ReviewStateSignal
{
    public static SignalResult Evaluate(PullRequestSnapshot pullRequest, int weight)
    {
        if (pullRequest.IsDraft)
        {
            return Result(0, "Draft: not ready for review");
        }

        var decisions = LatestDecisionPerReviewer(pullRequest);

        var changesRequested = ReviewersWith(decisions, ReviewState.ChangesRequested);
        if (changesRequested.Count > 0)
        {
            return Result(0.75, $"Changes requested by {Plural.List(changesRequested)}");
        }

        var approved = ReviewersWith(decisions, ReviewState.Approved);
        if (approved.Count > 0)
        {
            return Result(0, $"Approved by {Plural.List(approved)}");
        }

        if (pullRequest.RequestedReviewers.Count > 0)
        {
            return Result(0.5, $"Waiting on review from {Plural.List(pullRequest.RequestedReviewers)}");
        }

        if (decisions.Count > 0)
        {
            return Result(0.5, $"Commented on by {Plural.List(decisions.Keys.ToList())}, not approved yet");
        }

        return Result(1, "No reviewer assigned");

        SignalResult Result(double fraction, string reason) =>
            SignalResult.FromFraction(ScoringSignal.ReviewState, fraction, weight, reason);
    }

    /// <summary>
    /// Reviewer to their current decision: Approved, ChangesRequested, or Commented when they have not decided
    /// (or their decision was dismissed). Keys keep the order reviewers first appeared.
    /// </summary>
    private static Dictionary<string, ReviewState> LatestDecisionPerReviewer(PullRequestSnapshot pullRequest)
    {
        var decisions = new Dictionary<string, ReviewState>(StringComparer.OrdinalIgnoreCase);
        var reviews = pullRequest.Reviews
            .Where(r => !string.Equals(r.Reviewer, pullRequest.Author, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.SubmittedAt);

        foreach (var review in reviews)
        {
            decisions[review.Reviewer] = review.State switch
            {
                ReviewState.Approved or ReviewState.ChangesRequested => review.State,
                ReviewState.Dismissed => ReviewState.Commented,
                _ => decisions.GetValueOrDefault(review.Reviewer, ReviewState.Commented),
            };
        }

        return decisions;
    }

    private static List<string> ReviewersWith(Dictionary<string, ReviewState> decisions, ReviewState state) =>
        decisions.Where(d => d.Value == state).Select(d => d.Key).ToList();
}
