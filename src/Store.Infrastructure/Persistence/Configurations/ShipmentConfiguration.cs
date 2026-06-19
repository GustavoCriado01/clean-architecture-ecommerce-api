using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.OrderId).IsRequired();
        // 1 frete por pedido nesta v1.
        builder.HasIndex(s => s.OrderId).IsUnique();

        builder.Property(s => s.Status).HasConversion<int>().IsRequired();
        builder.Property(s => s.ExternalShipmentId).HasMaxLength(200);
        builder.Property(s => s.TrackingCode).HasMaxLength(100);
        builder.Property(s => s.LastError).HasMaxLength(2000);
        builder.Property(s => s.RetryCount).IsRequired();

        builder.Property(s => s.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(s => s.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();

        // Worker varre fretes por status (retry de criação/cancelamento).
        builder.HasIndex(s => s.Status);

        builder.Ignore(s => s.DomainEvents);
    }
}
