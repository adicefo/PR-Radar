namespace PrRadar.Api.GuestDemo;

/// <summary>A guest user just created, and when their session (and the user) expires.</summary>
public sealed record GuestSession(int UserId, string Login, DateTimeOffset ExpiresAt);
