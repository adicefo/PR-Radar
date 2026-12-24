namespace PrRadar.Api.GitHub.Demo;

/// <summary>A made-up pull request with everything GitHub would return about it.</summary>
/// <param name="UnresolvedComments">What the unresolved comment count query returns for it.</param>
public sealed record DemoPullRequest(
    GitHubPullRequest PullRequest,
    IReadOnlyList<GitHubPullRequestFile> Files,
    IReadOnlyList<GitHubReview> Reviews,
    IReadOnlyList<GitHubCheck> Checks,
    int UnresolvedComments)
{
    /// <summary>Checks that replace <see cref="Checks"/> from a moment on, as if CI finished then.</summary>
    public (DateTimeOffset At, IReadOnlyList<GitHubCheck> Checks)? LaterChecks { get; init; }

    /// <summary>When the pull request gets merged, if it does while the app runs.</summary>
    public DateTimeOffset? MergesAt { get; init; }

    /// <summary>The pull request as GitHub would list it at <paramref name="now"/>.</summary>
    public GitHubPullRequest At(DateTimeOffset now) =>
        MergesAt is { } merged && now >= merged
            ? PullRequest with { UpdatedAt = merged, ClosedAt = merged, MergedAt = merged }
            : PullRequest;

    public bool IsOpenAt(DateTimeOffset now) => At(now).ClosedAt is null;

    public IReadOnlyList<GitHubCheck> ChecksAt(DateTimeOffset now) =>
        LaterChecks is { } later && now >= later.At ? later.Checks : Checks;
}
