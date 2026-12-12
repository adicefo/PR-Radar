namespace PrRadar.Api.Users;

/// <summary>Looks up a user's decrypted GitHub token for a server-side GitHub call.</summary>
public interface IUserTokenStore
{
    /// <summary>Returns null when the user does not exist or the token cannot be decrypted.</summary>
    Task<string?> GetAccessTokenAsync(int userId, CancellationToken cancellationToken);
}
