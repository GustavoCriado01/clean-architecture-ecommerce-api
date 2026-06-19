using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Configuration;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> builder)
    {
        builder.ToTable("FeatureFlags");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Key).IsRequired().HasMaxLength(120);
        builder.HasIndex(f => f.Key).IsUnique();

        builder.Property(f => f.Name).IsRequired().HasMaxLength(160);
        builder.Property(f => f.Description).HasMaxLength(1000);
        builder.Property(f => f.Category).HasConversion<int>().IsRequired();
        builder.Property(f => f.IsEnabled).IsRequired();
        builder.Property(f => f.DefaultValue).IsRequired();
        builder.Property(f => f.IsCritical).IsRequired();
        builder.Property(f => f.RequiresReasonToChange).IsRequired();

        builder.Property(f => f.LastChangedAt);
        builder.Property(f => f.LastChangedByAdminUserId);
        builder.Property(f => f.LastChangeReason).HasMaxLength(1000);
        builder.Property(f => f.MetadataJson);
        builder.Property(f => f.CreatedAt).IsRequired();
        builder.Property(f => f.UpdatedAt).IsRequired();

        builder.HasIndex(f => f.Category);
        builder.HasIndex(f => f.IsEnabled);
        builder.HasIndex(f => f.IsCritical);

        builder.Ignore(f => f.DomainEvents);
    }
}
