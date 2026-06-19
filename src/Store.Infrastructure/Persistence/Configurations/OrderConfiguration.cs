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
        // ADR-040: rastreabilidade do carrinho de origem (NÃO único — carrinho reusável).
        builder.Property(o => o.CartId);
        builder.HasIndex(o => o.CartId);

        builder.Property(o => o.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(o => o.CouponCode).HasMaxLength(50);

        builder.Property(o => o.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // ADR-048: última atividade do pedido (transição/rastreio). Default no banco
        // para linhas existentes = CreatedAt via migration.
        builder.Property(o => o.UpdatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(o => o.UpdatedAt);

        builder.Property(o => o.TrackingCode).HasMaxLength(100);

        // SNAPSHOT de endereço (ADR-037) — colunas ShippingAddress_* preservadas; o
        // destinatário é novo. Owned dedicado (OrderAddressSnapshot).
        builder.OwnsOne(o => o.ShippingAddress, address =>
        {
            address.Property(p => p.RecipientName).HasColumnName("ShippingAddress_RecipientName").IsRequired().HasMaxLength(200);
            address.Property(p => p.RecipientPhone).HasColumnName("ShippingAddress_RecipientPhone").HasMaxLength(40);
            address.Property(p => p.RecipientDocument).HasColumnName("ShippingAddress_RecipientDocument").HasMaxLength(40);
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

        // SNAPSHOT do cliente (ADR-037).
        builder.OwnsOne(o => o.CustomerSnapshot, cs =>
        {
            cs.Property(p => p.Name).HasColumnName("CustomerSnapshot_Name").IsRequired().HasMaxLength(200);
            cs.Property(p => p.Email).HasColumnName("CustomerSnapshot_Email").IsRequired().HasMaxLength(254);
            cs.Property(p => p.Phone).HasColumnName("CustomerSnapshot_Phone").HasMaxLength(40);
            cs.Property(p => p.Document).HasColumnName("CustomerSnapshot_Document").HasMaxLength(40);
            cs.Property(p => p.Type).HasColumnName("CustomerSnapshot_Type").HasConversion<int?>();
        });
        builder.Navigation(o => o.CustomerSnapshot).IsRequired();

        // SNAPSHOT do cupom (ADR-037) — opcional.
        builder.OwnsOne(o => o.CouponSnapshot, coupon =>
        {
            coupon.Property(p => p.Code).HasColumnName("CouponSnapshot_Code").HasMaxLength(50);
            coupon.Property(p => p.Type).HasColumnName("CouponSnapshot_Type").HasConversion<int>();
            coupon.Property(p => p.Value).HasColumnName("CouponSnapshot_Value").HasColumnType("numeric(18,2)");
            coupon.Property(p => p.Description).HasColumnName("CouponSnapshot_Description").HasMaxLength(500);
            coupon.OwnsOne(p => p.DiscountAmount, money =>
            {
                money.Property(m => m.Amount).HasColumnName("CouponSnapshot_DiscountAmount").HasColumnType("numeric(18,2)");
                money.Property(m => m.Currency).HasColumnName("CouponSnapshot_DiscountCurrency").HasMaxLength(3);
            });
        });

        // SNAPSHOT do frete (ADR-037).
        builder.OwnsOne(o => o.ShippingSnapshot, ship =>
        {
            ship.OwnsOne(p => p.Cost, money =>
            {
                money.Property(m => m.Amount).HasColumnName("ShippingSnapshot_Cost").HasColumnType("numeric(18,2)").IsRequired();
                money.Property(m => m.Currency).HasColumnName("ShippingSnapshot_Currency").HasMaxLength(3).IsRequired();
            });
            ship.Navigation(p => p.Cost).IsRequired();
            ship.Property(p => p.EstimatedDeliveryDays).HasColumnName("ShippingSnapshot_EstimatedDeliveryDays");
            ship.Property(p => p.DestinationZipCode).HasColumnName("ShippingSnapshot_DestinationZipCode").HasMaxLength(20);
            ship.Property(p => p.ServiceName).HasColumnName("ShippingSnapshot_ServiceName").HasMaxLength(100);
            // ADR-039: origem do cálculo (cotação/estimado) + mensagem amigável.
            ship.Property(p => p.Source).HasColumnName("ShippingSnapshot_Source").HasConversion<int>().HasDefaultValue(ShippingQuoteSource.ProviderQuote);
            ship.Property(p => p.Message).HasColumnName("ShippingSnapshot_Message").HasMaxLength(300);
            ship.Ignore(p => p.IsEstimated);
        });
        builder.Navigation(o => o.ShippingSnapshot).IsRequired();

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
            // SNAPSHOT do produto (ADR-037).
            items.Property(i => i.ProductSku).IsRequired().HasMaxLength(100);
            items.Property(i => i.ProductImageUrl).HasMaxLength(1000);
            items.Property(i => i.ProductCategoryId).IsRequired();
            items.Property(i => i.ProductCategoryName).HasMaxLength(200);
            items.Property(i => i.PriceSource).HasConversion<int>().IsRequired();
            items.Property(i => i.Quantity).IsRequired();

            ConfigureItemMoney(items, i => i.UnitPrice, "UnitPrice", required: true);
            ConfigureItemMoney(items, i => i.OriginalUnitPrice, "OriginalUnitPrice", required: true);
            ConfigureItemMoney(items, i => i.LineTotal, "LineTotal", required: true);
            // PromotionalUnitPrice é DERIVADO (PriceSource + UnitPrice) — não persiste.
            items.Ignore(i => i.PromotionalUnitPrice);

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

    private static void ConfigureItemMoney(
        OwnedNavigationBuilder<Order, OrderItem> items,
        System.Linq.Expressions.Expression<Func<OrderItem, Store.Domain.ValueObjects.Money?>> selector,
        string prefix,
        bool required)
    {
        items.OwnsOne(selector, money =>
        {
            var amount = money.Property(m => m.Amount)
                .HasColumnName($"{prefix}_Amount")
                .HasColumnType("numeric(18,2)");
            var currency = money.Property(m => m.Currency)
                .HasColumnName($"{prefix}_Currency")
                .HasMaxLength(3);

            // Owned opcional (ex.: PromotionalUnitPrice): EF torna as colunas nullable
            // automaticamente — NÃO chamar IsRequired(false) em decimal (erro EF).
            if (required)
            {
                amount.IsRequired();
                currency.IsRequired();
            }
        });
        if (required)
            items.Navigation(selector).IsRequired();
    }
}
