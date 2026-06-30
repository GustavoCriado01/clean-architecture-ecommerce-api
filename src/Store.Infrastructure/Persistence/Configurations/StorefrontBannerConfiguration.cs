using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Promotions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class StorefrontBannerConfiguration : IEntityTypeConfiguration<StorefrontBanner>
{
    public void Configure(EntityTypeBuilder<StorefrontBanner> builder)
    {
        builder.ToTable("StorefrontBanners");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Placement).HasConversion<int>().IsRequired();
        builder.Property(b => b.Title).IsRequired().HasMaxLength(150);
        builder.Property(b => b.Subtitle).HasMaxLength(300);
        builder.Property(b => b.CtaLabel).HasMaxLength(60);
        builder.Property(b => b.CtaUrl).HasMaxLength(2048);
        builder.Property(b => b.ImageUrl).HasMaxLength(2048);
        builder.Property(b => b.ImageStorageKey).HasMaxLength(512);
        builder.Property(b => b.SortOrder).IsRequired();
        builder.Property(b => b.IsEnabled).IsRequired();
        builder.Property(b => b.StartsAt).HasColumnType("timestamp with time zone");
        builder.Property(b => b.EndsAt).HasColumnType("timestamp with time zone");
        builder.Property(b => b.ModalDelaySeconds);
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();

        builder.HasIndex(b => new { b.Placement, b.IsEnabled, b.SortOrder });

        builder.Ignore(b => b.DomainEvents);
    }
}
