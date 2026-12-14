using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class TrackedRepositoryUserConfiguration : IEntityTypeConfiguration<TrackedRepositoryUser>
{
    public void Configure(EntityTypeBuilder<TrackedRepositoryUser> builder)
    {
        builder.HasKey(t => new { t.TrackedRepositoryId, t.UserId });

        builder.HasOne(t => t.TrackedRepository)
            .WithMany(r => r.Users)
            .HasForeignKey(t => t.TrackedRepositoryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.UserId);
    }
}
