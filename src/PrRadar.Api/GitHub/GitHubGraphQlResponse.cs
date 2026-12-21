namespace PrRadar.Api.GitHub;

/// <summary>A raw answer from GitHub's GraphQL API.</summary>
/// <param name="RateLimitResetsAt">From the response headers: when the rate limit resets, if GitHub said so.</param>
public sealed record GitHubGraphQlResponse(string Body, DateTimeOffset? RateLimitResetsAt);
