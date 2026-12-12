namespace PrRadar.Api.GitHub;

public sealed record GitHubUser(long Id, string Login, string? Name, string? AvatarUrl);
