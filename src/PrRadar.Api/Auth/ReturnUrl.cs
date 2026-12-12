namespace PrRadar.Api.Auth;

public static class ReturnUrl
{
    /// <summary>
    /// Keeps a post-login redirect inside this app. Anything that is not a local path ("/..."),
    /// including protocol-relative URLs such as "//evil.com" or "/\evil.com", becomes "/".
    /// </summary>
    public static string Sanitize(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl[0] != '/')
        {
            return "/";
        }

        if (returnUrl.Length > 1 && returnUrl[1] is '/' or '\\')
        {
            return "/";
        }

        return returnUrl.Any(char.IsControl) ? "/" : returnUrl;
    }
}
