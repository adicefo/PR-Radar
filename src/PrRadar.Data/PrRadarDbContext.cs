using Microsoft.EntityFrameworkCore;

namespace PrRadar.Data;

public sealed class PrRadarDbContext(DbContextOptions<PrRadarDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrRadarDbContext).Assembly);
    }
}
