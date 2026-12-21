namespace PrRadar.Api.Web;

/// <summary>
/// Serves the built React app from wwwroot, so one container answers both the app and its API on the same origin
/// (the sign-in cookie and the GitHub callback depend on that). In development wwwroot is absent and Vite serves the app.
/// </summary>
public static class WebAppExtensions
{
    private static readonly StaticFileOptions StaticFiles = new()
    {
        OnPrepareResponse = context =>
            context.Context.Response.Headers.CacheControl = WebAppCachePolicy.CacheControlFor(context.Context.Request.Path),
    };

    public static WebApplication UseWebAppStaticFiles(this WebApplication app)
    {
        app.UseStaticFiles(StaticFiles);
        return app;
    }

    /// <summary>Map last: only requests no endpoint matched fall through to here.</summary>
    public static IEndpointRouteBuilder MapWebAppFallback(this IEndpointRouteBuilder app)
    {
        // An unknown API path is a 404, never the app's HTML. The literal "api" segment makes this
        // fallback win over the catch-all below.
        app.MapFallback("/api/{**path}", () => TypedResults.NotFound());

        // Any other path that is not a file is a client-side route (/repos, /settings): send index.html.
        app.MapFallbackToFile("index.html", StaticFiles);
        return app;
    }
}
