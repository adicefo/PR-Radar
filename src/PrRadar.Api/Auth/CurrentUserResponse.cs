namespace PrRadar.Api.Auth;

public sealed record CurrentUserResponse(string Login, string? Name, string? AvatarUrl);
