using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ProcessedExternalEventConfiguration : IEntityTypeConfiguration<ProcessedExternalEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedExternalEvent> builder)
    {
        builder.ToTable("ProcessedExternalEvents");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Provider).IsRequired().HasMaxLength(50);
        builder.Property(e => e.ProviderEventId).IsRequired().HasMaxLength(200);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.OrderId);
        builder.Property(e => e.PaymentId);
        builder.Property(e => e.ProcessedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(e => e.CorrelationId).HasMaxLength(128);
        builder.Property(e => e.ResultHash).HasMaxLength(128);

        // Idempotência: (provider, providerEventId) é único — uma corrida resulta
        // em violação de unicidade no SaveChanges (ADR-036).
        builder.HasIndex(e => new { e.Provider, e.ProviderEventId }).IsUnique();
    }
}
