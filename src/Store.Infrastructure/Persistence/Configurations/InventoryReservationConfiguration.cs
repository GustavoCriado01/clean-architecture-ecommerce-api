using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Inventory;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class InventoryReservationConfiguration : IEntityTypeConfiguration<InventoryReservation>
{
    public void Configure(EntityTypeBuilder<InventoryReservation> builder)
    {
        builder.ToTable("InventoryReservations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.ProductId).IsRequired();
        builder.Property(r => r.OrderId).IsRequired();
        builder.Property(r => r.CustomerId).IsRequired();
        builder.Property(r => r.Quantity).IsRequired();
        builder.Property(r => r.Status).HasConversion<int>().IsRequired();
        builder.Property(r => r.ExpiresAt).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();

        // Consultas quentes: soma de ativas por produto, e busca por pedido.
        builder.HasIndex(r => new { r.ProductId, r.Status });
        builder.HasIndex(r => r.OrderId);
        builder.HasIndex(r => new { r.Status, r.ExpiresAt });

        builder.Ignore(r => r.DomainEvents);
    }
}
