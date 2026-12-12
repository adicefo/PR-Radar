using PrRadar.Api.Auth;

namespace PrRadar.Tests.Auth;

public sealed class ReturnUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/dashboard")]
    [InlineData("/repos/acme/api?tab=open#top")]
    public void Keeps_local_paths(string returnUrl)
    {
        Assert.Equal(returnUrl, ReturnUrl.Sanitize(returnUrl));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("dashboard")]
    [InlineData("/ok\r\nSet-Cookie: x=1")]
    public void Replaces_anything_else_with_root(string? returnUrl)
    {
        Assert.Equal("/", ReturnUrl.Sanitize(returnUrl));
    }
}
