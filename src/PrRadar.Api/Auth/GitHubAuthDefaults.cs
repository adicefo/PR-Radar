namespace PrRadar.Api.Auth;

public static class GitHubAuthDefaults
{
    public const string AuthenticationScheme = "GitHub";

    /// <summary>Must match the OAuth App's callback URL on GitHub (through the Vite proxy in development).</summary>
    public const string CallbackPath = "/api/auth/callback/github";

    public const string AuthorizationEndpoint = "https://github.com/login/oauth/authorize";

    public const string TokenEndpoint = "https://github.com/login/oauth/access_token";

    public const string CookieName = "prradar_auth";
}
