using Microsoft.AspNetCore.Http;
using PrRadar.Api.Web;

namespace PrRadar.Tests.Web;

public sealed class WebAppCachePolicyTests
{
    [Theory]
    [InlineData("/assets/index-B1x2y3z4.js")]
    [InlineData("/assets/RiskOverview-Ab12Cd34.js")]
    [InlineData("/ASSETS/index-B1x2y3z4.css")]
    public void Hashed_assets_are_cached_for_a_year(string path) =>
        Assert.Equal(WebAppCachePolicy.Immutable, WebAppCachePolicy.CacheControlFor(new PathString(path)));

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/repos/acme/api")]
    [InlineData("/favicon.svg")]
    [InlineData("/assetsfoo/index.js")]
    [InlineData("")]
    public void Everything_else_is_revalidated_so_a_new_release_loads(string path) =>
        Assert.Equal(WebAppCachePolicy.Revalidate, WebAppCachePolicy.CacheControlFor(new PathString(path)));
}
