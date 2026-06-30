using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Promotions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class FeaturedProductConfiguration : IEntityTypeConfiguration<FeaturedProduct>
{
    public void Configure(EntityTypeBuilder<FeaturedProduct> builder)
    {
        builder.ToTable("FeaturedProducts");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Section).HasConversion<int>().IsRequired();
        builder.Property(f => f.ProductId).IsRequired();
        builder.Property(f => f.SortOrder).IsRequired();
        builder.Property(f => f.CreatedAt).IsRequired();

        // Um produto aparece no máximo uma vez por seção.
        builder.HasIndex(f => new { f.Section, f.ProductId }).IsUnique();
        builder.HasIndex(f => new { f.Section, f.SortOrder });

        builder.Ignore(f => f.DomainEvents);
    }
}
