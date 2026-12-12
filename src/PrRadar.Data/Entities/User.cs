namespace PrRadar.Data.Entities;

/// <summary>
/// A person who signed in with GitHub. The access token is stored encrypted and is never sent to the browser.
/// </summary>
public sealed class User
{
    public int Id { get; set; }

    /// <summary>GitHub's numeric user id. Stable even if the user renames their account.</summary>
    public long GitHubId { get; set; }

    public required string Login { get; set; }

    public string? Name { get; set; }

    public string? AvatarUrl { get; set; }

    /// <summary>The GitHub OAuth access token, encrypted with ASP.NET Core Data Protection.</summary>
    public required string EncryptedAccessToken { get; set; }

    /// <summary>The scopes GitHub granted, comma separated, for example "read:user,repo".</summary>
    public required string GrantedScopes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastLoginAt { get; set; }
}
