using Npgsql;
using PrRadar.Data;

namespace PrRadar.Api.GitHub.Demo;

public static class DemoGitHubConfiguration
{
    /// <summary>
    /// When <see cref="DemoGitHubOptions.Enabled"/> is on, points the connection string at the demo database and
    /// returns true. Call before the database is registered. Throws outside the Development environment, so a
    /// deployed app can never show made-up data.
    /// </summary>
    public static bool UseDemoGitHubIfEnabled(this WebApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(DemoGitHubOptions.SectionName).Get<DemoGitHubOptions>()
            ?? new DemoGitHubOptions();
        if (!options.Enabled)
        {
            return false;
        }

        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{DemoGitHubOptions.SectionName}:Enabled works only in the Development environment.");
        }

        if (string.IsNullOrWhiteSpace(options.DatabaseName))
        {
            throw new InvalidOperationException($"{DemoGitHubOptions.SectionName}:DatabaseName must not be empty.");
        }

        var key = $"ConnectionStrings:{DependencyInjection.ConnectionStringName}";
        var connectionString = builder.Configuration[key]
            ?? throw new InvalidOperationException(
                $"Connection string '{DependencyInjection.ConnectionStringName}' is not configured.");

        var demoConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = options.DatabaseName,
        }.ConnectionString;
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>(key, demoConnectionString)]);
        return true;
    }
}
