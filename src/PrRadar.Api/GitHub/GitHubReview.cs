using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub;

/// <summary>A submitted review. Pending (unsubmitted) reviews are never returned.</summary>
public sealed record GitHubReview(long Id, string ReviewerLogin, ReviewState State, DateTimeOffset SubmittedAt);
