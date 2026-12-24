using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Npgsql;
using PrRadar.Api.GitHub.Demo;

namespace PrRadar.Tests.GitHub.Demo;

public sealed class DemoGitHubConfigurationTests
{
    private const string ConnectionString = "Host=localhost;Port=5433;Database=prradar;Username=prradar;Password=secret";

    [Fact]
    public void Is_off_unless_enabled_and_leaves_the_connection_string_alone()
    {
        var builder = Builder("Development", enabled: false);

        Assert.False(builder.UseDemoGitHubIfEnabled());
        Assert.Equal(ConnectionString, builder.Configuration.GetConnectionString("PrRadar"));
    }

    [Fact]
    public void Uses_its_own_database_in_development()
    {
        var builder = Builder("Development", enabled: true);

        Assert.True(builder.UseDemoGitHubIfEnabled());
        var demo = new NpgsqlConnectionStringBuilder(builder.Configuration.GetConnectionString("PrRadar"));
        Assert.Equal(("prradar_demo", "localhost", 5433, "prradar"), (demo.Database, demo.Host, demo.Port, demo.Username));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Refuses_to_start_outside_development(string environment)
    {
        var builder = Builder(environment, enabled: true);

        Assert.Throws<InvalidOperationException>(() => builder.UseDemoGitHubIfEnabled());
    }

    private static WebApplicationBuilder Builder(string environment, bool enabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(
        [
            new KeyValuePair<string, string?>("ConnectionStrings:PrRadar", ConnectionString),
            new KeyValuePair<string, string?>("DemoGitHub:Enabled", enabled ? "true" : "false"),
        ]);
        return builder;
    }
}
