using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class ScoringSettingsConfiguration : IEntityTypeConfiguration<ScoringSettings>
{
    public void Configure(EntityTypeBuilder<ScoringSettings> builder)
    {
        builder.ToTable("ScoringSettings");
        builder.HasKey(s => s.UserId);

        builder.HasOne(s => s.User)
            .WithOne()
            .HasForeignKey<ScoringSettings>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
