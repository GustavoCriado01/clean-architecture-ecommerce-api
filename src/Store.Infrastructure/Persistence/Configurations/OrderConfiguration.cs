using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Orders;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.OrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(o => o.OrderNumber).IsUnique();

        builder.Property(o => o.CustomerId).IsRequired();
        builder.HasIndex(o => o.CustomerId);

        builder.Property(o => o.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(o => o.CouponCode).HasMaxLength(50);

        builder.Property(o => o.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.OwnsOne(o => o.ShippingAddress, address =>
        {
            address.Property(p => p.Street).HasColumnName("ShippingAddress_Street").IsRequired().HasMaxLength(200);
            address.Property(p => p.Number).HasColumnName("ShippingAddress_Number").IsRequired().HasMaxLength(20);
            address.Property(p => p.Complement).HasColumnName("ShippingAddress_Complement").HasMaxLength(100);
            address.Property(p => p.Neighborhood).HasColumnName("ShippingAddress_Neighborhood").IsRequired().HasMaxLength(100);
            address.Property(p => p.City).HasColumnName("ShippingAddress_City").IsRequired().HasMaxLength(100);
            address.Property(p => p.State).HasColumnName("ShippingAddress_State").IsRequired().HasMaxLength(50);
            address.Property(p => p.ZipCode).HasColumnName("ShippingAddress_ZipCode").IsRequired().HasMaxLength(20);
            address.Property(p => p.Country).HasColumnName("ShippingAddress_Country").IsRequired().HasMaxLength(50);
        });
        builder.Navigation(o => o.ShippingAddress).IsRequired();

        ConfigureMoney(builder, o => o.Subtotal, "Subtotal");
        ConfigureMoney(builder, o => o.ShippingCost, "ShippingCost");
        ConfigureMoney(builder, o => o.Discount, "Discount");
        ConfigureMoney(builder, o => o.Total, "Total");

        builder.OwnsMany(o => o.Items, items =>
        {
            items.ToTable("OrderItems");
            items.WithOwner().HasForeignKey("OrderId");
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

        builder.Metadata.FindNavigation(nameof(Order.Items))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(o => o.DomainEvents);
    }

    private static void ConfigureMoney(
        EntityTypeBuilder<Order> builder,
        System.Linq.Expressions.Expression<Func<Order, Store.Domain.ValueObjects.Money?>> selector,
        string prefix)
    {
        builder.OwnsOne(selector, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName($"{prefix}_Amount")
                .HasColumnType("numeric(18,2)")
                .IsRequired();
            money.Property(m => m.Currency)
                .HasColumnName($"{prefix}_Currency")
                .HasMaxLength(3)
                .IsRequired();
        });
        builder.Navigation(selector).IsRequired();
    }
}
