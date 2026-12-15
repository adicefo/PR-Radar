using PrRadar.Core.Models;

namespace PrRadar.Api.Pulls;

public sealed record PullRequestReviewResponse(string Reviewer, ReviewState State, DateTimeOffset SubmittedAt);
