using Microsoft.EntityFrameworkCore;
using Npgsql;
using PrRadar.Data;
using Testcontainers.PostgreSql;

namespace PrRadar.Tests.Data;

/// <summary>
/// One real PostgreSQL 17 container (the docker-compose version) for every database test (Docker must be running). Each test gets its own,
/// freshly migrated database, so tests never see each other's rows and the migrations are tested too.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17").Build();

    public Task InitializeAsync() => container.StartAsync();

    public Task DisposeAsync() => container.DisposeAsync().AsTask();

    /// <summary>Creates and migrates a new empty database, and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var connectionString = NewDatabaseConnectionString();

        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync();
        return connectionString;
    }

    /// <summary>A connection string for a database that does not exist yet. Migrating creates it.</summary>
    public string NewDatabaseConnectionString() =>
        new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
        }.ConnectionString;

    public static PrRadarDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<PrRadarDbContext>().UseNpgsql(connectionString).Options);
}
