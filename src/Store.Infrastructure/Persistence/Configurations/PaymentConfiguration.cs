using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.OrderId).IsRequired();
        builder.HasIndex(p => p.OrderId);

        // ADR-040: no máximo UM pagamento ativo por pedido. Status terminais de falha
        // (Refused=3, Canceled=4) ficam fora do índice → permitem nova tentativa.
        // Última linha de defesa contra criação concorrente de pagamentos duplicados.
        builder.HasIndex(p => p.OrderId)
            .IsUnique()
            .HasFilter("\"Status\" NOT IN (3, 4)")
            .HasDatabaseName("UX_Payments_OrderId_Active");

        // Concurrency token (ADR-040): xmin (coluna de sistema do PostgreSQL) como
        // token de concorrência otimista, via propriedade shadow — sem coluna nova.
        builder.Property<uint>("Version").HasColumnName("xmin").HasColumnType("xid").IsRowVersion();

        builder.Property(p => p.Method).IsRequired().HasMaxLength(50);

        builder.Property(p => p.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(p => p.RefusalReason).HasMaxLength(500);

        // Resiliência operacional (ADR-034).
        builder.Property(p => p.ExternalPaymentId).HasMaxLength(200);
        builder.HasIndex(p => p.ExternalPaymentId);
        builder.Property(p => p.RefundFailureReason).HasMaxLength(500);

        // Reconciliação de cobrança incerta (ADR-039).
        builder.Property(p => p.RequiresReconciliation).IsRequired().HasDefaultValue(false);
        builder.Property(p => p.ReconciliationReason).HasMaxLength(500);
        builder.Property(p => p.ReconciliationRequestedAt).HasColumnType("timestamp with time zone");
        // Acelera a varredura do job de reconciliação.
        builder.HasIndex(p => p.RequiresReconciliation);

        // Snapshot histórico do pagamento (ADR-037) — sem dado sensível de cartão.
        builder.Property(p => p.Provider).HasMaxLength(100);
        builder.Property(p => p.Installments);
        builder.Property(p => p.CardBrand).HasMaxLength(40);
        builder.Property(p => p.CardLast4).HasMaxLength(4);

        builder.Property(p => p.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(p => p.ProcessedAt)
            .HasColumnType("timestamp with time zone");

        builder.OwnsOne(p => p.Amount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("Amount_Amount")
                .HasColumnType("numeric(18,2)")
                .IsRequired();
            money.Property(m => m.Currency)
                .HasColumnName("Amount_Currency")
                .HasMaxLength(3)
                .IsRequired();
        });
        builder.Navigation(p => p.Amount).IsRequired();

        builder.Ignore(p => p.DomainEvents);
    }
}
