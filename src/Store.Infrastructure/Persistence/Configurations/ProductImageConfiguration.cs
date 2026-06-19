using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Products;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("ProductImages");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.ProductId).IsRequired();
        builder.Property(i => i.StorageKey).IsRequired().HasMaxLength(512);
        builder.Property(i => i.Url).IsRequired().HasMaxLength(2048);
        builder.Property(i => i.ThumbnailUrl).HasMaxLength(2048);
        builder.Property(i => i.AltText).IsRequired().HasMaxLength(300);
        builder.Property(i => i.SortOrder).IsRequired();
        builder.Property(i => i.IsMain).IsRequired();
        builder.Property(i => i.ContentType).IsRequired().HasMaxLength(100);
        builder.Property(i => i.SizeBytes).IsRequired();
        builder.Property(i => i.CreatedAt).IsRequired();

        builder.HasIndex(i => new { i.ProductId, i.SortOrder });

        builder.Ignore(i => i.DomainEvents);
    }
}
