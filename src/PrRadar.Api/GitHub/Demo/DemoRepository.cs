namespace PrRadar.Api.GitHub.Demo;

/// <summary>A made-up repository and how GitHub behaves for it.</summary>
/// <param name="IsMember">Listed among the user's own repositories.</param>
/// <param name="IsReviewing">Found by the "repositories I review in" search.</param>
/// <param name="ReviewedByDemoUser">Open pull requests the demo user has submitted a review on.</param>
public sealed record DemoRepository(
    GitHubRepo Repo,
    bool IsMember,
    bool IsReviewing,
    IReadOnlyList<DemoPullRequest> PullRequests,
    IReadOnlyList<int> ReviewedByDemoUser)
{
    /// <summary>GitHub answers 404 when its pull requests are listed, as if the user lost access.</summary>
    public bool NotFound { get; init; }

    /// <summary>The unresolved comment count query fails, as GraphQL sometimes does.</summary>
    public bool CommentCountFails { get; init; }
}
