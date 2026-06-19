using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Finance;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class FinancialReconciliationRunConfiguration : IEntityTypeConfiguration<FinancialReconciliationRun>
{
    public void Configure(EntityTypeBuilder<FinancialReconciliationRun> builder)
    {
        builder.ToTable("FinancialReconciliationRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Provider).IsRequired().HasMaxLength(50);
        builder.Property(r => r.Currency).IsRequired().HasMaxLength(3);
        builder.Property(r => r.Status).HasConversion<int>().IsRequired();
        builder.Property(r => r.TriggeredBy).HasConversion<int>().IsRequired();
        builder.Property(r => r.FailureReason).HasMaxLength(1000);
        builder.Property(r => r.MetadataJson);

        builder.Property(r => r.PeriodStart).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.PeriodEnd).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.StartedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.FinishedAt).HasColumnType("timestamp with time zone");
        builder.Property(r => r.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();

        OwnedMoney(builder, r => r.TotalInternalGrossAmount, "TotalInternalGross");
        OwnedMoney(builder, r => r.TotalProviderGrossAmount, "TotalProviderGross");
        OwnedMoney(builder, r => r.TotalProviderNetAmount, "TotalProviderNet");
        OwnedMoney(builder, r => r.TotalProviderFeesAmount, "TotalProviderFees");
        OwnedMoney(builder, r => r.TotalRefundedAmount, "TotalRefunded");
        OwnedMoney(builder, r => r.TotalChargebackAmount, "TotalChargeback");
        OwnedMoney(builder, r => r.GrossDifferenceAmount, "GrossDifference");
        OwnedMoney(builder, r => r.NetDifferenceAmount, "NetDifference");

        builder.HasMany(r => r.Items)
            .WithOne()
            .HasForeignKey(i => i.RunId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Items).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => r.Provider);
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.PeriodStart);
        builder.HasIndex(r => r.PeriodEnd);
        builder.HasIndex(r => r.CreatedAt);

        builder.Ignore(r => r.DomainEvents);
    }

    private static void OwnedMoney(
        EntityTypeBuilder<FinancialReconciliationRun> builder,
        System.Linq.Expressions.Expression<System.Func<FinancialReconciliationRun, Money?>> selector,
        string columnPrefix)
    {
        builder.OwnsOne(selector, money =>
        {
            money.Property(m => m.Amount).HasColumnName($"{columnPrefix}_Amount").HasColumnType("numeric(18,2)").IsRequired();
            money.Property(m => m.Currency).HasColumnName($"{columnPrefix}_Currency").HasMaxLength(3).IsRequired();
        });
        builder.Navigation(selector).IsRequired();
    }
}
