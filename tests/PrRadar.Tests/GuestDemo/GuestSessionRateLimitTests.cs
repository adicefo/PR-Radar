using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using PrRadar.Api.GuestDemo;

namespace PrRadar.Tests.GuestDemo;

public sealed class GuestSessionRateLimitTests
{
    private static readonly GuestDemoOptions Options = new() { SessionsPerHourPerAddress = 2 };

    [Fact]
    public void Allows_the_configured_number_of_sessions_per_hour_and_refuses_the_next()
    {
        using var limiter = CreateLimiter("203.0.113.7");

        for (var i = 0; i < Options.SessionsPerHourPerAddress; i++)
        {
            using var allowed = limiter.AttemptAcquire();
            Assert.True(allowed.IsAcquired);
        }

        using var refused = limiter.AttemptAcquire();
        Assert.False(refused.IsAcquired);
    }

    [Fact]
    public void Each_address_has_its_own_limit_and_requests_without_one_share_a_limit()
    {
        Assert.Equal("address:203.0.113.7", GuestSessionRateLimit.GetPartition("203.0.113.7", Options).PartitionKey);
        Assert.Equal("address:198.51.100.1", GuestSessionRateLimit.GetPartition("198.51.100.1", Options).PartitionKey);
        Assert.Equal("address:unknown", GuestSessionRateLimit.GetPartition(null, Options).PartitionKey);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:aaaa:bbbb:1:2:3:4", "2001:db8:aaaa:bbbb::/64")]
    [InlineData("2001:db8:aaaa:bbbb:ffff:ffff:ffff:ffff", "2001:db8:aaaa:bbbb::/64")]
    public void Addresses_in_one_ipv6_64_block_share_a_limit_and_ipv4_is_used_as_it_is(string address, string expected)
    {
        Assert.Equal(expected, GuestSessionRateLimit.Normalize(IPAddress.Parse(address)));
    }

    [Fact]
    public void Different_ipv6_64_blocks_have_different_limits_and_a_missing_address_has_none()
    {
        Assert.NotEqual(
            GuestSessionRateLimit.Normalize(IPAddress.Parse("2001:db8:aaaa:bbbb::1")),
            GuestSessionRateLimit.Normalize(IPAddress.Parse("2001:db8:aaaa:bbbc::1")));
        Assert.Null(GuestSessionRateLimit.Normalize(null));
    }

    [Fact]
    public async Task A_refused_session_gets_429_with_retry_after_and_a_readable_title()
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddOptions().AddProblemDetails().BuildServiceProvider(),
        };
        context.Response.Body = new MemoryStream();
        using var limiter = CreateLimiter("203.0.113.7");
        for (var i = 0; i < Options.SessionsPerHourPerAddress; i++)
        {
            limiter.AttemptAcquire().Dispose();
        }

        using var refused = limiter.AttemptAcquire();
        var policy = new GuestSessionRateLimit(Microsoft.Extensions.Options.Options.Create(Options));
        Assert.NotNull(policy.OnRejected);
        await policy.OnRejected(new OnRejectedContext { HttpContext = context, Lease = refused }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        var seconds = int.Parse(context.Response.Headers.RetryAfter.ToString(), CultureInfo.InvariantCulture);
        Assert.InRange(seconds, 1, 3600);

        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.StartsWith(
            "Too many demo sessions were started from your network. Try again in ",
            body.RootElement.GetProperty("title").GetString());
    }

    private static RateLimiter CreateLimiter(string address)
    {
        var partition = GuestSessionRateLimit.GetPartition(address, Options);
        return partition.Factory(partition.PartitionKey);
    }
}
