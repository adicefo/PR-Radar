using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasIndex(u => u.GitHubId).IsUnique();

        // Only guests are ever looked up by creation time, to delete expired ones.
        builder.HasIndex(u => u.CreatedAt).HasFilter("\"IsGuest\"");

        builder.Property(u => u.Login).HasMaxLength(39);
        builder.Property(u => u.Name).HasMaxLength(255);
        builder.Property(u => u.AvatarUrl).HasMaxLength(2048);
        builder.Property(u => u.GrantedScopes).HasMaxLength(512);
    }
}
