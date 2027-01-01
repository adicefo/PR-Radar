using System.Security.Claims;
using PrRadar.Api.Auth;

namespace PrRadar.Tests.Auth;

public sealed class ClaimsPrincipalExtensionsTests
{
    [Fact]
    public void Reads_the_user_id_claim()
    {
        Assert.Equal(42, PrincipalWith("42").GetUserId());
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData(" 7")]
    [InlineData("99999999999")]
    public void Returns_null_for_malformed_ids(string value)
    {
        Assert.Null(PrincipalWith(value).GetUserId());
    }

    [Fact]
    public void Returns_null_when_the_claim_is_missing()
    {
        Assert.Null(new ClaimsPrincipal(new ClaimsIdentity()).GetUserId());
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("True", false)]
    [InlineData("false", false)]
    public void Is_a_guest_only_with_the_guest_claim_set_to_true(string value, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(PrRadarClaimTypes.Guest, value)], "test"));

        Assert.Equal(expected, principal.IsGuest());
    }

    [Fact]
    public void Is_not_a_guest_without_the_guest_claim()
    {
        Assert.False(PrincipalWith("42").IsGuest());
    }

    private static ClaimsPrincipal PrincipalWith(string userId) =>
        new(new ClaimsIdentity([new Claim(PrRadarClaimTypes.UserId, userId)], "test"));
}
