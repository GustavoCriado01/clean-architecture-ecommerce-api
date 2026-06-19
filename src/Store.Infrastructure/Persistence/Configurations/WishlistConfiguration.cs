using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Customers;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class WishlistConfiguration : IEntityTypeConfiguration<CustomerWishlistItem>
{
    public void Configure(EntityTypeBuilder<CustomerWishlistItem> builder)
    {
        builder.ToTable("CustomerWishlistItems");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();

        builder.Property(w => w.CustomerId).IsRequired();
        builder.Property(w => w.ProductId).IsRequired();
        builder.Property(w => w.CreatedAt).IsRequired();

        // Um produto não pode ser favoritado duas vezes pelo mesmo cliente.
        builder.HasIndex(w => new { w.CustomerId, w.ProductId }).IsUnique();
        // Listagem por cliente, mais recentes primeiro.
        builder.HasIndex(w => new { w.CustomerId, w.CreatedAt });

        builder.Ignore(w => w.DomainEvents);
    }
}
