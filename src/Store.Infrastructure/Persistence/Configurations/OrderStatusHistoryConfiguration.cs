using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Orders;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistoryEntry>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistoryEntry> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();

        builder.Property(h => h.OrderId).IsRequired();
        builder.HasIndex(h => h.OrderId);

        builder.Property(h => h.PreviousStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(h => h.NewStatus).HasConversion<string>().IsRequired().HasMaxLength(32);

        builder.Property(h => h.ChangedByUserId);
        builder.Property(h => h.ChangedByRole).HasMaxLength(16);
        builder.Property(h => h.Reason).HasMaxLength(500);

        builder.Property(h => h.CreatedAt).IsRequired();

        builder.Ignore(h => h.DomainEvents);
    }
}
