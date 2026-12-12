using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using PrRadar.Data;

namespace PrRadar.Api.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// Cookie sign-in backed by GitHub OAuth. API calls without a valid cookie get 401, never a redirect.
    /// </summary>
    public static IServiceCollection AddGitHubAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<GitHubAuthOptions>()
            .Bind(configuration.GetSection(GitHubAuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Keys live in Postgres so tokens and cookies stay readable across restarts and containers.
        services.AddDataProtection()
            .SetApplicationName("PrRadar")
            .PersistKeysToDbContext<PrRadarDbContext>();

        services.AddScoped<GitHubOAuthEvents>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = GitHubAuthDefaults.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true;
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOAuth(GitHubAuthDefaults.AuthenticationScheme, "GitHub", _ => { });

        services.AddOptions<OAuthOptions>(GitHubAuthDefaults.AuthenticationScheme)
            .Configure<IOptions<GitHubAuthOptions>>((options, gitHubOptions) =>
            {
                var gitHub = gitHubOptions.Value;
                options.ClientId = gitHub.ClientId;
                options.ClientSecret = gitHub.ClientSecret;
                options.AuthorizationEndpoint = GitHubAuthDefaults.AuthorizationEndpoint;
                options.TokenEndpoint = GitHubAuthDefaults.TokenEndpoint;
                options.CallbackPath = GitHubAuthDefaults.CallbackPath;
                options.UsePkce = true;
                options.SaveTokens = false;
                options.EventsType = typeof(GitHubOAuthEvents);

                // GitHub's redirect back is a top-level GET, which Lax cookies survive. The default (None)
                // needs HTTPS, so on http://localhost the browser would drop it and sign-in would fail.
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;

                options.Scope.Clear();
                foreach (var scope in gitHub.Scopes)
                {
                    options.Scope.Add(scope);
                }
            });

        services.AddAuthorization();
        return services;
    }
}
