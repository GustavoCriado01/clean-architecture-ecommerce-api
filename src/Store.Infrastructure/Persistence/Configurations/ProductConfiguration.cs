using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Products;
using Store.Infrastructure.Persistence.Conversions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).IsRequired().HasMaxLength(2000);
        builder.Property(p => p.Stock).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.CategoryId).IsRequired();

        builder.Property(p => p.Sku)
            .HasConversion(new SkuConverter())
            .IsRequired()
            .HasMaxLength(32);
        builder.HasIndex(p => p.Sku).IsUnique();

        builder.OwnsOne(p => p.Price, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("Price_Amount")
                .HasColumnType("numeric(18,2)")
                .IsRequired();
            money.Property(m => m.Currency)
                .HasColumnName("Price_Currency")
                .HasMaxLength(3)
                .IsRequired();
        });
        builder.Navigation(p => p.Price).IsRequired();

        builder.OwnsOne(p => p.PromotionalPrice, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("PromotionalPrice_Amount")
                .HasColumnType("numeric(18,2)");
            money.Property(m => m.Currency)
                .HasColumnName("PromotionalPrice_Currency")
                .HasMaxLength(3);
        });
        builder.Navigation(p => p.PromotionalPrice).IsRequired(false);

        builder.HasIndex(p => p.CategoryId);

        builder.Ignore(p => p.EffectivePrice);
        builder.Ignore(p => p.DomainEvents);
    }
}
