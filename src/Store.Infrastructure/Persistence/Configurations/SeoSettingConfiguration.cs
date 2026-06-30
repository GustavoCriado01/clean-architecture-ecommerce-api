using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Seo;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class SeoSettingConfiguration : IEntityTypeConfiguration<SeoSetting>
{
    public void Configure(EntityTypeBuilder<SeoSetting> builder)
    {
        builder.ToTable("SeoSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.PageKey).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => s.PageKey).IsUnique();

        builder.Property(s => s.Title).HasMaxLength(200);
        builder.Property(s => s.Description).HasMaxLength(320);
        builder.Property(s => s.OgImageUrl).HasMaxLength(2048);
        builder.Property(s => s.UpdatedAt).IsRequired();

        builder.Ignore(s => s.DomainEvents);
    }
}
