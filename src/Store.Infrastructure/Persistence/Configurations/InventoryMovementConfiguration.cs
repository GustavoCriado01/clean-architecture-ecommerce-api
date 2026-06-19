using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Inventory;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("InventoryMovements");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.ProductId).IsRequired();
        builder.Property(m => m.ProductNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(m => m.ProductSkuSnapshot).IsRequired().HasMaxLength(64);
        builder.Property(m => m.QuantityChange).IsRequired();
        builder.Property(m => m.MovementType).HasConversion<int>().IsRequired();
        builder.Property(m => m.Reason).HasMaxLength(500);
        builder.Property(m => m.OrderNumber).HasMaxLength(50);
        builder.Property(m => m.PerformedByNameSnapshot).HasMaxLength(200);
        builder.Property(m => m.Notes).HasMaxLength(1000);

        builder.Property(m => m.PhysicalBefore).IsRequired();
        builder.Property(m => m.PhysicalAfter).IsRequired();
        builder.Property(m => m.ReservedBefore).IsRequired();
        builder.Property(m => m.ReservedAfter).IsRequired();
        builder.Property(m => m.AvailableBefore).IsRequired();
        builder.Property(m => m.AvailableAfter).IsRequired();

        builder.HasIndex(m => m.ProductId);
        builder.HasIndex(m => m.CreatedAt);
        builder.HasIndex(m => m.MovementType);
        builder.HasIndex(m => m.OrderId);
        builder.HasIndex(m => m.OrderNumber);
        builder.HasIndex(m => m.PerformedByUserId);
        builder.HasIndex(m => m.ProductSkuSnapshot);

        // Dedup de movimento (ADR-040): único quando há chave — impede baixa/movimento
        // duplicado para o mesmo evento operacional (consume/refund/cancel).
        builder.Property(m => m.DedupKey).HasMaxLength(120);
        builder.HasIndex(m => m.DedupKey).IsUnique().HasFilter("\"DedupKey\" IS NOT NULL");

        builder.Ignore(m => m.DomainEvents);
    }
}
