using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Invoices;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class OrderInvoiceConfiguration : IEntityTypeConfiguration<OrderInvoice>
{
    public void Configure(EntityTypeBuilder<OrderInvoice> builder)
    {
        builder.ToTable("OrderInvoices");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.OrderId).IsRequired();
        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(60);
        builder.Property(i => i.InvoiceKey).IsRequired().HasMaxLength(100);
        builder.Property(i => i.InvoiceFileUrl).HasMaxLength(1000);
        builder.Property(i => i.InvoiceStorageKey).HasMaxLength(500);
        builder.Property(i => i.InvoiceXmlUrl).HasMaxLength(1000);
        builder.Property(i => i.InvoiceXmlStorageKey).HasMaxLength(500);
        builder.Property(i => i.IsCancelled).IsRequired();
        builder.Property(i => i.IsDeleted).IsRequired();
        builder.Property(i => i.CreatedAt).IsRequired();
        builder.Property(i => i.UpdatedAt).IsRequired();

        // 1 pedido → 1 nota fiscal ativa (índice único parcial, ignora excluídas).
        builder.HasIndex(i => i.OrderId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(i => i.CreatedAt);
        builder.HasIndex(i => i.InvoiceNumber);

        builder.Ignore(i => i.DomainEvents);
    }
}
