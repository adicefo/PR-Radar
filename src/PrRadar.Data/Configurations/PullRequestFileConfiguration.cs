using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class PullRequestFileConfiguration : IEntityTypeConfiguration<PullRequestFile>
{
    public void Configure(EntityTypeBuilder<PullRequestFile> builder)
    {
        builder.ToTable("PullRequestFiles");
        builder.HasIndex(f => f.PullRequestId);
        builder.Property(f => f.Status).HasMaxLength(32);
    }
}
