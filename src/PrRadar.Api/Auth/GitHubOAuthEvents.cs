using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using PrRadar.Api.GitHub;
using PrRadar.Api.Users;

namespace PrRadar.Api.Auth;

/// <summary>
/// Runs when GitHub redirects back after sign-in: saves the user and their encrypted token,
/// and puts only the user id and login in the cookie. The token itself never goes into the cookie.
/// </summary>
public sealed class GitHubOAuthEvents(
    IGitHubApi gitHub,
    UserAccountService users,
    ILogger<GitHubOAuthEvents> logger) : OAuthEvents
{
    public override async Task CreatingTicket(OAuthCreatingTicketContext context)
    {
        var accessToken = context.AccessToken
            ?? throw new InvalidOperationException("GitHub did not return an access token.");
        var identity = context.Identity
            ?? throw new InvalidOperationException("The sign-in identity is missing.");
        var cancellationToken = context.HttpContext.RequestAborted;

        var gitHubUser = await gitHub.GetCurrentUserAsync(accessToken, cancellationToken);
        var user = await users.UpsertFromGitHubAsync(
            gitHubUser, accessToken, ReadGrantedScopes(context.TokenResponse), cancellationToken);

        identity.AddClaim(new Claim(PrRadarClaimTypes.UserId, user.Id.ToString(CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ClaimTypes.Name, user.Login));

        logger.LogInformation("User {Login} signed in with GitHub", user.Login);
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        // The user declined on GitHub, the state check failed, or saving the user failed.
        logger.LogWarning(context.Failure, "GitHub sign-in failed");
        context.Response.Redirect("/?loginError=1");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    private static string ReadGrantedScopes(OAuthTokenResponse tokenResponse) =>
        tokenResponse.Response?.RootElement is { ValueKind: JsonValueKind.Object } root
        && root.TryGetProperty("scope", out var scope)
        && scope.ValueKind == JsonValueKind.String
            ? scope.GetString() ?? string.Empty
            : string.Empty;
}
