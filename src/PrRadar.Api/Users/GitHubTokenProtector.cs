using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace PrRadar.Api.Users;

/// <summary>Encrypts GitHub access tokens before they are stored, and decrypts them for GitHub calls.</summary>
public sealed class GitHubTokenProtector(IDataProtectionProvider provider, ILogger<GitHubTokenProtector> logger)
{
    // Changing this string makes every stored token unreadable, so bump the version only on purpose.
    private const string Purpose = "PrRadar.GitHubAccessToken.v1";

    private readonly IDataProtector protector = provider.CreateProtector(Purpose);

    public string Protect(string accessToken) => protector.Protect(accessToken);

    /// <summary>Returns the token, or null when it cannot be decrypted (for example after the keys were lost).</summary>
    public string? Unprotect(string protectedToken)
    {
        try
        {
            return protector.Unprotect(protectedToken);
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(ex, "A stored GitHub token could not be decrypted; the user must sign in again");
            return null;
        }
    }
}
