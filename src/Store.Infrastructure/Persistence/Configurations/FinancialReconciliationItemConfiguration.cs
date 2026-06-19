using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Finance;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class FinancialReconciliationItemConfiguration : IEntityTypeConfiguration<FinancialReconciliationItem>
{
    public void Configure(EntityTypeBuilder<FinancialReconciliationItem> builder)
    {
        builder.ToTable("FinancialReconciliationItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.RunId).IsRequired();
        builder.Property(i => i.Provider).IsRequired().HasMaxLength(50);
        builder.Property(i => i.ExternalPaymentId).HasMaxLength(200);
        builder.Property(i => i.ExternalOrderReference).HasMaxLength(100);

        builder.Property(i => i.DivergenceType).HasConversion<int>().IsRequired();
        builder.Property(i => i.Severity).HasConversion<int>().IsRequired();
        builder.Property(i => i.Status).HasConversion<int>().IsRequired();

        builder.Property(i => i.InternalStatus).HasConversion<int?>();
        builder.Property(i => i.ProviderStatus).HasMaxLength(40);
        builder.Property(i => i.PaymentMethod).HasMaxLength(50);

        builder.Property(i => i.ReviewNote).HasMaxLength(2000);
        builder.Property(i => i.MetadataJson);

        builder.Property(i => i.ReviewedAt).HasColumnType("timestamp with time zone");
        builder.Property(i => i.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(i => i.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();

        RequiredMoney(builder, i => i.DifferenceAmount, "Difference");
        OptionalMoney(builder, i => i.InternalAmount, "Internal");
        OptionalMoney(builder, i => i.ProviderGrossAmount, "ProviderGross");
        OptionalMoney(builder, i => i.ProviderNetAmount, "ProviderNet");
        OptionalMoney(builder, i => i.ProviderFeeAmount, "ProviderFee");
        OptionalMoney(builder, i => i.ProviderRefundAmount, "ProviderRefund");
        OptionalMoney(builder, i => i.ChargebackAmount, "Chargeback");

        builder.HasIndex(i => i.RunId);
        builder.HasIndex(i => i.PaymentId);
        builder.HasIndex(i => i.OrderId);
        builder.HasIndex(i => i.ExternalPaymentId);
        builder.HasIndex(i => i.DivergenceType);
        builder.HasIndex(i => i.Severity);
        builder.HasIndex(i => i.Status);
        // Idempotência do motor: no máximo um item por (Run, Payment).
        builder.HasIndex(i => new { i.RunId, i.PaymentId })
            .IsUnique()
            .HasFilter("\"PaymentId\" IS NOT NULL")
            .HasDatabaseName("UX_FinReconItems_Run_Payment");
        // E por (Run, ExternalPaymentId) quando vier só do lado externo.
        builder.HasIndex(i => new { i.RunId, i.ExternalPaymentId })
            .IsUnique()
            .HasFilter("\"ExternalPaymentId\" IS NOT NULL AND \"PaymentId\" IS NULL")
            .HasDatabaseName("UX_FinReconItems_Run_External");

        builder.Ignore(i => i.DomainEvents);
    }

    private static void RequiredMoney(
        EntityTypeBuilder<FinancialReconciliationItem> builder,
        System.Linq.Expressions.Expression<System.Func<FinancialReconciliationItem, Money?>> selector,
        string prefix)
    {
        builder.OwnsOne(selector, money =>
        {
            money.Property(m => m.Amount).HasColumnName($"{prefix}_Amount").HasColumnType("numeric(18,2)").IsRequired();
            money.Property(m => m.Currency).HasColumnName($"{prefix}_Currency").HasMaxLength(3).IsRequired();
        });
        builder.Navigation(selector).IsRequired();
    }

    private static void OptionalMoney(
        EntityTypeBuilder<FinancialReconciliationItem> builder,
        System.Linq.Expressions.Expression<System.Func<FinancialReconciliationItem, Money?>> selector,
        string prefix)
    {
        builder.OwnsOne(selector, money =>
        {
            money.Property(m => m.Amount).HasColumnName($"{prefix}_Amount").HasColumnType("numeric(18,2)");
            money.Property(m => m.Currency).HasColumnName($"{prefix}_Currency").HasMaxLength(3);
        });
    }
}
