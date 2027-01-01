using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PrRadar.Tests.Data;

namespace PrRadar.Tests.Api;

/// <summary>The guest demo through real HTTP requests: the whole pipeline, with cookies, on a real PostgreSQL.</summary>
[Collection(PostgresCollection.Name)]
public sealed partial class GuestDemoEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private ApiFactory? factory;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task Reports_whether_the_demo_is_on_and_how_long_a_session_lasts()
    {
        var browser = Start().CreateBrowser();

        var status = await browser.GetFromJsonAsync<JsonElement>("/api/auth/demo");

        Assert.True(status.GetProperty("enabled").GetBoolean());
        Assert.Equal(24, status.GetProperty("sessionHours").GetInt32());
    }

    [Fact]
    public async Task Starting_a_session_is_404_while_the_guest_demo_is_off()
    {
        var browser = Start(guestDemoEnabled: false).CreateBrowser();

        var status = await browser.GetFromJsonAsync<JsonElement>("/api/auth/demo");
        var response = await browser.PostAsync("/api/auth/demo", content: null);

        Assert.False(status.GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await GuestCountAsync());
    }

    [Fact]
    public async Task Starting_a_session_signs_in_a_guest_on_the_demo_repositories_with_a_cookie_that_ends_with_the_session()
    {
        var browser = Start().CreateBrowser();

        var response = await browser.PostAsync("/api/auth/demo", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var expires = CookieExpiry(response);
        Assert.InRange(expires, DateTimeOffset.UtcNow.AddHours(23), DateTimeOffset.UtcNow.AddHours(25));

        var me = await browser.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.True(me.GetProperty("isGuest").GetBoolean());
        Assert.Equal("demo-user", me.GetProperty("login").GetString());

        var tracked = await browser.GetFromJsonAsync<JsonElement>("/api/repos/tracked");
        Assert.Equal(
            ["acme/mobile-app", "acme/platform", "demo-user/payments-api", "demo-user/web-dashboard"],
            tracked.EnumerateArray().Select(r => $"{r.GetProperty("owner").GetString()}/{r.GetProperty("name").GetString()}").Order());
        Assert.Equal(1, await GuestCountAsync());
    }

    [Fact]
    public async Task Someone_already_signed_in_keeps_their_session()
    {
        var browser = Start().CreateBrowser();
        var userId = await AddRealUserAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/demo");
        request.Headers.Add(ApiFactory.UserHeader, userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var response = await browser.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(0, await GuestCountAsync());
    }

    [Fact]
    public async Task A_guest_with_a_live_session_keeps_it()
    {
        var browser = Start().CreateBrowser();
        await browser.PostAsync("/api/auth/demo", content: null);

        var again = await browser.PostAsync("/api/auth/demo", content: null);

        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.False(again.Headers.Contains("Set-Cookie"));
        Assert.Equal(1, await GuestCountAsync());
    }

    [Fact]
    public async Task A_guest_whose_row_is_gone_gets_a_new_session_instead_of_a_silent_no_op()
    {
        var browser = Start().CreateBrowser();
        await browser.PostAsync("/api/auth/demo", content: null);
        await using (var db = factory!.CreateDbContext())
        {
            await db.Users.Where(u => u.IsGuest).ExecuteDeleteAsync();
        }

        var again = await browser.PostAsync("/api/auth/demo", content: null);

        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.True(again.Headers.Contains("Set-Cookie"));
        var me = await browser.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(1, await GuestCountAsync());
    }

    [Fact]
    public async Task Refuses_with_503_and_a_readable_title_when_the_guest_cap_is_reached()
    {
        var api = Start(maxActiveGuests: 1);
        Assert.Equal(HttpStatusCode.NoContent, (await api.CreateBrowser().PostAsync("/api/auth/demo", content: null)).StatusCode);

        var refused = await api.CreateBrowser().PostAsync("/api/auth/demo", content: null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.False(refused.Headers.Contains("Set-Cookie"));
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("busy", problem.GetProperty("title").GetString());
        Assert.Equal(1, await GuestCountAsync());
    }

    [Fact]
    public async Task Signing_out_deletes_a_guest()
    {
        var browser = Start().CreateBrowser();
        await browser.PostAsync("/api/auth/demo", content: null);

        var response = await browser.PostAsync("/api/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await GuestCountAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Signing_out_never_deletes_a_real_user()
    {
        var browser = Start().CreateBrowser();
        var userId = await AddRealUserAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add(ApiFactory.UserHeader, userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var response = await browser.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var db = factory!.CreateDbContext();
        Assert.True(await db.Users.AnyAsync(u => u.Id == userId));
    }

    [Fact]
    public async Task A_guest_cannot_sign_out_as_someone_else_by_claiming_a_real_users_id()
    {
        // A guest claim on a real user's id must not delete that user: only rows with IsGuest set can be deleted.
        var browser = Start().CreateBrowser();
        var userId = await AddRealUserAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add(ApiFactory.UserHeader, userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add(ApiFactory.GuestHeader, "true");
        await browser.SendAsync(request);

        await using var db = factory!.CreateDbContext();
        Assert.True(await db.Users.AnyAsync(u => u.Id == userId));
    }

    private ApiFactory Start(bool guestDemoEnabled = true, int maxActiveGuests = 200) =>
        factory = new ApiFactory(postgres.NewDatabaseConnectionString(), guestDemoEnabled, maxActiveGuests);

    private async Task<int> AddRealUserAsync()
    {
        await using var db = factory!.CreateDbContext();
        return await TestData.AddUserAsync(db, "real-person");
    }

    private async Task<int> GuestCountAsync()
    {
        await using var db = factory!.CreateDbContext();
        return await db.Users.CountAsync(u => u.IsGuest);
    }

    /// <summary>When the sign-in cookie set by this response expires.</summary>
    private static DateTimeOffset CookieExpiry(HttpResponseMessage response)
    {
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("prradar_auth=", StringComparison.Ordinal));
        var expires = ExpiresPattern().Match(cookie);
        Assert.True(expires.Success, "The cookie must have an expiry, not end with the browser session.");
        return DateTimeOffset.Parse(expires.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("expires=([^;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExpiresPattern();
}
