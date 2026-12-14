using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class TrackedRepositoryConfiguration : IEntityTypeConfiguration<TrackedRepository>
{
    public void Configure(EntityTypeBuilder<TrackedRepository> builder)
    {
        builder.HasIndex(r => r.GitHubId).IsUnique();

        builder.Property(r => r.Owner).HasMaxLength(39);
        builder.Property(r => r.Name).HasMaxLength(100);
        builder.Property(r => r.DefaultBranch).HasMaxLength(255);
        builder.Property(r => r.HtmlUrl).HasMaxLength(2048);
        builder.Property(r => r.LastSyncError).HasMaxLength(1024);

        builder.HasMany(r => r.PullRequests)
            .WithOne(p => p.TrackedRepository)
            .HasForeignKey(p => p.TrackedRepositoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
