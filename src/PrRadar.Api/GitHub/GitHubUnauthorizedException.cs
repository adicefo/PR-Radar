namespace PrRadar.Api.GitHub;

/// <summary>The stored token is missing, revoked or expired. The user has to sign in again.</summary>
public sealed class GitHubUnauthorizedException(Exception? innerException = null)
    : Exception("GitHub rejected the access token. Sign in again.", innerException);
