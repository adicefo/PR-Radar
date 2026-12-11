using Microsoft.EntityFrameworkCore;
using PrRadar.Data;

namespace PrRadar.Tests;

public sealed class DbContextModelTests
{
    [Fact]
    public void Model_builds_without_a_database_connection()
    {
        var options = new DbContextOptionsBuilder<PrRadarDbContext>()
            .UseNpgsql("Host=unused")
            .Options;

        using var context = new PrRadarDbContext(options);

        Assert.NotNull(context.Model);
    }
}
