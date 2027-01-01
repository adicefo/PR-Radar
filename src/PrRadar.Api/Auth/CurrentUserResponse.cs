namespace PrRadar.Api.Auth;

/// <param name="IsGuest">A guest trying the demo on made-up data, not signed in with GitHub.</param>
public sealed record CurrentUserResponse(string Login, string? Name, string? AvatarUrl, bool IsGuest);
