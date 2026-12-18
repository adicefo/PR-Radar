using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PrRadar.Api.Database;
using PrRadar.Tests.Data;

namespace PrRadar.Tests.Database;

[Collection(PostgresCollection.Name)]
public sealed class DatabaseMigratorTests(PostgresFixture postgres)
{
    [Fact]
    public async Task A_missing_database_is_created_with_every_migration_applied()
    {
        await using var db = PostgresFixture.CreateContext(postgres.NewDatabaseConnectionString());

        var applied = await new DatabaseMigrator(db, NullLogger<DatabaseMigrator>.Instance).MigrateAsync(CancellationToken.None);

        Assert.Equal(db.Database.GetMigrations(), applied);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task An_up_to_date_database_is_left_alone()
    {
        await using var db = PostgresFixture.CreateContext(await postgres.CreateDatabaseAsync());

        var applied = await new DatabaseMigrator(db, NullLogger<DatabaseMigrator>.Instance).MigrateAsync(CancellationToken.None);

        Assert.Empty(applied);
    }
}
