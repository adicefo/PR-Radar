using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PrRadar.Data.Entities;

namespace PrRadar.Data;

public sealed class PrRadarDbContext(DbContextOptions<PrRadarDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<TrackedRepository> TrackedRepositories => Set<TrackedRepository>();

    public DbSet<TrackedRepositoryUser> TrackedRepositoryUsers => Set<TrackedRepositoryUser>();

    public DbSet<PullRequest> PullRequests => Set<PullRequest>();

    public DbSet<ScoringSettings> ScoringSettings => Set<ScoringSettings>();

    /// <summary>Keys that encrypt stored GitHub tokens and sign-in cookies.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrRadarDbContext).Assembly);
    }
}
