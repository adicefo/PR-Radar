using Microsoft.EntityFrameworkCore;
using PrRadar.Data;

namespace PrRadar.Api.Database;

/// <summary>Brings the database schema up to date. Creates the database first if it does not exist.</summary>
public sealed class DatabaseMigrator(PrRadarDbContext db, ILogger<DatabaseMigrator> logger)
{
    /// <summary>Applies every pending migration and returns their names, oldest first (empty when up to date).</summary>
    public async Task<IReadOnlyList<string>> MigrateAsync(CancellationToken cancellationToken)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pending.Count == 0)
        {
            logger.LogInformation("Database schema is up to date");
            return pending;
        }

        logger.LogInformation("Applying {Count} database migrations: {Migrations}", pending.Count, pending);
        await db.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Database migrations applied");
        return pending;
    }
}
