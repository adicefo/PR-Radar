using PrRadar.Core.Models;

namespace PrRadar.Tests.Scoring;

/// <summary>Builds pull request snapshots for scoring tests. Everything is fixed, so tests never depend on the clock.</summary>
internal static class TestPullRequests
{
    public static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    public static PullRequestSnapshot Create(
        bool isDraft = false,
        DateTimeOffset? createdAt = null,
        DateTimeOffset? updatedAt = null,
        IReadOnlyList<FileChange>? files = null,
        IReadOnlyList<string>? requestedReviewers = null,
        IReadOnlyList<ReviewSnapshot>? reviews = null,
        IReadOnlyList<CheckSnapshot>? checks = null,
        int? unresolvedThreads = null) =>
        new()
        {
            Number = 42,
            Author = "author",
            IsDraft = isDraft,
            CreatedAt = createdAt ?? Now,
            UpdatedAt = updatedAt ?? createdAt ?? Now,
            Files = files ?? [],
            RequestedReviewers = requestedReviewers ?? [],
            Reviews = reviews ?? [],
            Checks = checks ?? [],
            UnresolvedThreads = unresolvedThreads,
        };

    public static FileChange File(string path, int additions = 1, int deletions = 0) => new(path, additions, deletions);

    public static ReviewSnapshot Review(string reviewer, ReviewState state, int minutesAgo = 60) =>
        new(reviewer, state, Now.AddMinutes(-minutesAgo));

    public static CheckSnapshot Check(string name, CheckOutcome outcome) => new(name, outcome);
}
