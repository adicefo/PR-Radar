using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using PrRadar.Api.Auth;

namespace PrRadar.Api.GuestDemo;

public static class GuestDemoEndpoints
{
    public static IServiceCollection AddGuestDemo(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<GuestDemoOptions>()
            .Bind(configuration.GetSection(GuestDemoOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<GuestDemoService>();
        services.AddHostedService<GuestCleanupWorker>();
        services.AddRateLimiter(limiter =>
            limiter.AddPolicy<string, GuestSessionRateLimit>(GuestSessionRateLimit.PolicyName));
        return services;
    }

    public static IEndpointRouteBuilder MapGuestDemoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth/demo").WithTags("Auth");

        group.MapGet("", (IOptions<GuestDemoOptions> options) =>
            TypedResults.Ok(new GuestDemoStatusResponse(options.Value.Enabled, options.Value.SessionHours)));

        group.MapPost("", StartSessionAsync).RequireRateLimiting(GuestSessionRateLimit.PolicyName);

        return app;
    }

    /// <summary>
    /// Signs the visitor in as a new guest. 404 while the guest demo is off. Someone already signed in keeps their
    /// session (a guest's too, while their guest still exists), so a cross-site form post can never swap a real user's
    /// session for a guest one. 503 while
    /// <see cref="GuestDemoOptions.MaxActiveGuests"/> guests exist.
    /// </summary>
    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> StartSessionAsync(
        HttpContext httpContext,
        ClaimsPrincipal principal,
        GuestDemoService guests,
        IOptions<GuestDemoOptions> options,
        CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        // A guest's cookie can outlive the guest (database reset, cleanup), so a guest is only "already signed in" if
        // their row still exists. Otherwise they get a new session, replacing the stale cookie.
        if (principal.GetUserId() is { } userId
            && (!principal.IsGuest() || await guests.IsActiveGuestAsync(userId, cancellationToken)))
        {
            return TypedResults.NoContent();
        }

        GuestSession session;
        try
        {
            session = await guests.StartAsync(cancellationToken);
        }
        catch (GuestDemoFullException)
        {
            // The web app shows this title as is.
            return TypedResults.Problem(
                title: "The demo is busy right now. Try again in a little while, or sign in with GitHub.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(PrRadarClaimTypes.UserId, session.UserId.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, session.Login),
                new Claim(PrRadarClaimTypes.Guest, "true"),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        // The cookie ends with the guest: no sliding renewal past the moment the cleanup deletes them.
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = session.ExpiresAt, AllowRefresh = false });

        return TypedResults.NoContent();
    }
}
