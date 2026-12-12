namespace PrRadar.Api.GitHub;

/// <summary>GitHub's rate limit was hit. <see cref="ResetsAt"/> says when requests are allowed again, if known.</summary>
public sealed class GitHubRateLimitException(DateTimeOffset? resetsAt, Exception? innerException = null)
    : Exception("GitHub's API rate limit was reached.", innerException)
{
    public DateTimeOffset? ResetsAt { get; } = resetsAt;
}
