using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrRadar.Data.Entities;

namespace PrRadar.Data.Configurations;

/// <remarks>
/// Free-form text that comes from GitHub (titles, paths, check names, labels) is stored as unbounded text, so an
/// unusually long value can never fail a sync. Lengths are only capped where GitHub guarantees them.
/// </remarks>
internal sealed class PullRequestConfiguration : IEntityTypeConfiguration<PullRequest>
{
    public void Configure(EntityTypeBuilder<PullRequest> builder)
    {
        builder.HasIndex(p => new { p.TrackedRepositoryId, p.Number }).IsUnique();

        builder.HasIndex(p => new { p.TrackedRepositoryId, p.State });

        builder.Property(p => p.State).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.HeadSha).HasMaxLength(64);
        builder.Property(p => p.HtmlUrl).HasMaxLength(2048);
        builder.Property(p => p.AuthorAvatarUrl).HasMaxLength(2048);

        builder.HasMany(p => p.Files).WithOne().HasForeignKey(f => f.PullRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Reviews).WithOne().HasForeignKey(r => r.PullRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Checks).WithOne().HasForeignKey(c => c.PullRequestId).OnDelete(DeleteBehavior.Cascade);
    }
}
