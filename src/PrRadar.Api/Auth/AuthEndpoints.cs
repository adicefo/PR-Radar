using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using PrRadar.Api.GuestDemo;
using PrRadar.Api.Users;

namespace PrRadar.Api.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        // Browser navigation, not fetch: GET /api/auth/login?returnUrl=/dashboard sends the user to GitHub.
        group.MapGet("/login", (string? returnUrl) =>
            TypedResults.Challenge(
                new AuthenticationProperties { RedirectUri = ReturnUrl.Sanitize(returnUrl) },
                [GitHubAuthDefaults.AuthenticationScheme]));

        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();

        group.MapPost("/logout", async (
            HttpContext httpContext,
            ClaimsPrincipal principal,
            GuestDemoService guests,
            CancellationToken cancellationToken) =>
        {
            if (principal.IsGuest() && principal.GetUserId() is { } userId)
            {
                // A guest who signs out cannot come back to the same session, so delete them now.
                await guests.EndAsync(userId, cancellationToken);
            }

            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.NoContent();
        });

        return app;
    }

    private static async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        UserAccountService users,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var user = principal.GetUserId() is { } userId
            ? await users.FindAsync(userId, cancellationToken)
            : null;

        if (user is null)
        {
            // A cookie for a user that no longer exists: clear it.
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(new CurrentUserResponse(user.Login, user.Name, user.AvatarUrl, user.IsGuest));
    }
}
