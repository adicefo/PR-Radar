using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class PullRequestReviewConfiguration : IEntityTypeConfiguration<PullRequestReview>
{
    public void Configure(EntityTypeBuilder<PullRequestReview> builder)
    {
        builder.ToTable("PullRequestReviews");
        builder.HasIndex(r => r.PullRequestId);
        builder.Property(r => r.State).HasConversion<string>().HasMaxLength(32);
    }
}
