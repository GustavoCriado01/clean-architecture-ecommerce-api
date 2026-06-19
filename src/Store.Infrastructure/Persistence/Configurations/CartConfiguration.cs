using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Carts;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.CustomerId).IsRequired();
        builder.HasIndex(c => c.CustomerId);

        // Auditoria temporal do carrinho. Default no banco garante backfill de
        // linhas existentes (carrinhos antigos não disparam recuperação imediata,
        // pois UpdatedAt fica = data da migração). O índice em UpdatedAt acelera
        // a varredura de carrinhos abandonados pelo job de recuperação.
        builder.Property(c => c.CreatedAt).IsRequired().HasDefaultValueSql("now()");
        builder.Property(c => c.UpdatedAt).IsRequired().HasDefaultValueSql("now()");
        builder.HasIndex(c => c.UpdatedAt);

        builder.OwnsMany(c => c.Items, items =>
        {
            items.ToTable("CartItems");
            items.WithOwner().HasForeignKey("CartId");
            items.HasKey(i => i.Id);
            items.Property(i => i.Id).ValueGeneratedNever();
            items.Property(i => i.ProductId).IsRequired();
            items.Property(i => i.ProductName).IsRequired().HasMaxLength(200);
            items.Property(i => i.Quantity).IsRequired();

            items.OwnsOne(i => i.UnitPrice, money =>
            {
                money.Property(m => m.Amount)
                    .HasColumnName("UnitPrice_Amount")
                    .HasColumnType("numeric(18,2)")
                    .IsRequired();
                money.Property(m => m.Currency)
                    .HasColumnName("UnitPrice_Currency")
                    .HasMaxLength(3)
                    .IsRequired();
            });
            items.Navigation(i => i.UnitPrice).IsRequired();

            items.Ignore(i => i.LineTotal);

            items.HasIndex(i => i.ProductId);
        });

        builder.Metadata.FindNavigation(nameof(Cart.Items))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.Total);
        builder.Ignore(c => c.DomainEvents);
    }
}
