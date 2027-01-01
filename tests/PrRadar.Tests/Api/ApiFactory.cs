using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PrRadar.Api.Auth;
using PrRadar.Data;
using PrRadar.Tests.Data;

namespace PrRadar.Tests.Api;

/// <summary>
/// The whole API running in memory on a fresh, migrated PostgreSQL database, for tests that go through HTTP. Nothing
/// reaches GitHub: the background sync is off, and the settings below are dummies.
/// <para>
/// Real sign-in is GitHub's OAuth, which a test cannot do. Send <see cref="UserHeader"/> with a user id to be that
/// user instead (add <see cref="GuestHeader"/> for a guest session); requests without it use the real cookie.
/// </para>
/// </summary>
internal sealed class ApiFactory(
    string connectionString,
    bool guestDemoEnabled = true,
    int maxActiveGuests = 200) : WebApplicationFactory<Program>
{
    public const string UserHeader = "X-Test-User";
    public const string GuestHeader = "X-Test-Guest";

    private const string TestScheme = "Test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:PrRadar", connectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("GitHub:ClientId", "test-client");
        builder.UseSetting("GitHub:ClientSecret", "test-secret");
        builder.UseSetting("Sync:Enabled", "false");
        builder.UseSetting("GuestDemo:Enabled", guestDemoEnabled.ToString());
        builder.UseSetting("GuestDemo:MaxActiveGuests", maxActiveGuests.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("GuestDemo:SessionsPerHourPerAddress", "1000");

        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestScheme, _ => { });
            services.PostConfigure<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme,
                options => options.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(UserHeader) ? TestScheme : null);
        });
    }

    /// <summary>A client that keeps cookies, like a browser, and does not follow redirects.</summary>
    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        HandleCookies = true,
        AllowAutoRedirect = false,
    });

    public PrRadarDbContext CreateDbContext() => PostgresFixture.CreateContext(connectionString);

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder), IAuthenticationSignOutHandler
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new List<Claim>
            {
                new(PrRadarClaimTypes.UserId, Request.Headers[UserHeader].ToString()),
            };
            if (Request.Headers.ContainsKey(GuestHeader))
            {
                claims.Add(new Claim(PrRadarClaimTypes.Guest, "true"));
            }

            var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, TestScheme)), TestScheme);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        public Task SignOutAsync(AuthenticationProperties? properties) => Task.CompletedTask;
    }
}
