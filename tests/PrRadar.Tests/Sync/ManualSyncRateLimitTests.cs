using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using PrRadar.Api.Auth;
using PrRadar.Api.Sync;

namespace PrRadar.Tests.Sync;

public sealed class ManualSyncRateLimitTests
{
    private static readonly SyncOptions Options = new() { ManualSyncPermitLimit = 3, ManualSyncWindowSeconds = 60 };

    [Fact]
    public void Allows_the_configured_number_of_syncs_per_window_and_refuses_the_next()
    {
        using var limiter = CreateLimiter(SignedIn(1));

        for (var i = 0; i < Options.ManualSyncPermitLimit; i++)
        {
            using var allowed = limiter.AttemptAcquire();
            Assert.True(allowed.IsAcquired);
        }

        using var refused = limiter.AttemptAcquire();
        Assert.False(refused.IsAcquired);
        Assert.True(refused.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter));
        Assert.InRange(retryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void Each_user_has_their_own_limit()
    {
        var alice = ManualSyncRateLimit.GetPartition(SignedIn(1), Options);
        var bob = ManualSyncRateLimit.GetPartition(SignedIn(2), Options);

        Assert.Equal("user:1", alice.PartitionKey);
        Assert.Equal("user:2", bob.PartitionKey);
    }

    [Fact]
    public void By_default_one_user_shares_a_limit_across_repositories()
    {
        var api = ManualSyncRateLimit.GetPartition(SignedIn(1, "acme", "api"), Options);
        var web = ManualSyncRateLimit.GetPartition(SignedIn(1, "acme", "web"), Options);

        Assert.Equal(ManualSyncLimitScope.User, new SyncOptions().ManualSyncLimitScope);
        Assert.Equal("user:1", api.PartitionKey);
        Assert.Equal(api.PartitionKey, web.PartitionKey);
    }

    [Fact]
    public void Per_repository_scope_gives_each_repository_its_own_limit_whatever_the_case()
    {
        var perRepo = new SyncOptions { ManualSyncPermitLimit = 1, ManualSyncLimitScope = ManualSyncLimitScope.UserAndRepo };

        var api = ManualSyncRateLimit.GetPartition(SignedIn(1, "Acme", "API"), perRepo);
        var apiAgain = ManualSyncRateLimit.GetPartition(SignedIn(1, "acme", "api"), perRepo);
        var web = ManualSyncRateLimit.GetPartition(SignedIn(1, "acme", "web"), perRepo);
        var otherUser = ManualSyncRateLimit.GetPartition(SignedIn(2, "acme", "api"), perRepo);

        Assert.Equal("user:1:repo:acme/api", api.PartitionKey);
        Assert.Equal(api.PartitionKey, apiAgain.PartitionKey);
        Assert.Equal("user:1:repo:acme/web", web.PartitionKey);
        Assert.Equal("user:2:repo:acme/api", otherUser.PartitionKey);
    }

    [Fact]
    public void Does_not_limit_requests_without_a_user()
    {
        var partition = ManualSyncRateLimit.GetPartition(new DefaultHttpContext(), Options);
        using var limiter = partition.Factory(partition.PartitionKey);

        for (var i = 0; i < 20; i++)
        {
            using var lease = limiter.AttemptAcquire();
            Assert.True(lease.IsAcquired);
        }
    }

    [Fact]
    public async Task A_refused_sync_gets_429_with_retry_after_and_a_readable_title()
    {
        var context = SignedIn(1);
        context.RequestServices = new ServiceCollection().AddOptions().AddProblemDetails().BuildServiceProvider();
        context.Response.Body = new MemoryStream();
        using var limiter = CreateLimiter(context);
        for (var i = 0; i < Options.ManualSyncPermitLimit; i++)
        {
            limiter.AttemptAcquire().Dispose();
        }

        using var refused = limiter.AttemptAcquire();
        await ManualSyncRateLimit.OnRejectedAsync(
            new OnRejectedContext { HttpContext = context, Lease = refused },
            CancellationToken.None);

        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        var seconds = int.Parse(context.Response.Headers.RetryAfter.ToString(), System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(seconds, 1, 60);

        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(
            $"Too many sync requests. Try again in {seconds} second{(seconds == 1 ? "" : "s")}.",
            body.RootElement.GetProperty("title").GetString());
    }

    private static RateLimiter CreateLimiter(HttpContext context)
    {
        var partition = ManualSyncRateLimit.GetPartition(context, Options);
        return partition.Factory(partition.PartitionKey);
    }

    private static DefaultHttpContext SignedIn(int userId, string owner = "acme", string name = "api")
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(PrRadarClaimTypes.UserId, userId.ToString(System.Globalization.CultureInfo.InvariantCulture))], "test")),
        };
        context.Request.RouteValues["owner"] = owner;
        context.Request.RouteValues["name"] = name;
        return context;
    }
}
