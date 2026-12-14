namespace PrRadar.Core.Models;

public sealed record ReviewSnapshot(string Reviewer, ReviewState State, DateTimeOffset SubmittedAt);
