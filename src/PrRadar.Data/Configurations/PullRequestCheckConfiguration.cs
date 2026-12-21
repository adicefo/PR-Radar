using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class PullRequestCheckConfiguration : IEntityTypeConfiguration<PullRequestCheck>
{
    public void Configure(EntityTypeBuilder<PullRequestCheck> builder)
    {
        builder.ToTable("PullRequestChecks");
        builder.HasIndex(c => c.PullRequestId);
        builder.Property(c => c.Outcome).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.FailureReason).HasMaxLength(200); // GitHubStateMapper cuts it to fit
        builder.Property(c => c.DetailsUrl).HasMaxLength(2048);
    }
}
