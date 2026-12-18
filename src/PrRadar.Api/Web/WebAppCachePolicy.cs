namespace PrRadar.Api.Web;

/// <summary>Cache-Control for the built React app's files.</summary>
public static class WebAppCachePolicy
{
    /// <summary>Vite puts every bundled file here with a content hash in its name, so it never changes.</summary>
    public const string HashedAssetsPath = "/assets";

    public const string Immutable = "public, max-age=31536000, immutable";

    /// <summary>Browsers may keep a copy but must check it first, so a new release shows up on the next load.</summary>
    public const string Revalidate = "no-cache";

    public static string CacheControlFor(PathString requestPath) =>
        requestPath.StartsWithSegments(HashedAssetsPath, StringComparison.OrdinalIgnoreCase) ? Immutable : Revalidate;
}
