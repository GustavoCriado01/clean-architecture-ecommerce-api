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

        // Conteúdo da vitrine (faixa de aviso + parcelamento/Pix).
        builder.Property(s => s.AnnouncementEnabled).IsRequired().HasDefaultValue(true);
        builder.Property(s => s.AnnouncementText).HasMaxLength(200);
        builder.Property(s => s.MaxInterestFreeInstallments).IsRequired().HasDefaultValue(10);
        builder.Property(s => s.ShowPixPrice).IsRequired().HasDefaultValue(true);
        builder.Property(s => s.PixDiscountPercent).IsRequired().HasDefaultValue(5);

        builder.Property(s => s.UpdatedAt).IsRequired();

        builder.Ignore(s => s.DomainEvents);
    }
}
