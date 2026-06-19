using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Settings;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.ToTable("StoreSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.StoreName).HasMaxLength(150);
        builder.Property(s => s.LogoUrl).HasMaxLength(2048);
        builder.Property(s => s.LogoStorageKey).HasMaxLength(512);
        builder.Property(s => s.HomeHeroImageUrl).HasMaxLength(2048);
        builder.Property(s => s.HomeHeroStorageKey).HasMaxLength(512);
        builder.Property(s => s.PrimaryColor).HasMaxLength(32);
        builder.Property(s => s.SecondaryColor).HasMaxLength(32);
        builder.Property(s => s.SupportEmail).HasMaxLength(200);
        builder.Property(s => s.SupportPhone).HasMaxLength(50);
        builder.Property(s => s.WebsiteUrl).HasMaxLength(2048);
        builder.Property(s => s.UpdatedAt).IsRequired();

        builder.Ignore(s => s.DomainEvents);
    }
}
