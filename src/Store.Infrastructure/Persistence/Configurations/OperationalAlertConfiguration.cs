using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class OperationalAlertConfiguration : IEntityTypeConfiguration<OperationalAlert>
{
    public void Configure(EntityTypeBuilder<OperationalAlert> builder)
    {
        builder.ToTable("OperationalAlerts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Type).HasConversion<int>().IsRequired();
        builder.Property(a => a.Severity).HasConversion<int>().IsRequired();
        builder.Property(a => a.Status).HasConversion<int>().IsRequired();

        builder.Property(a => a.Title).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).IsRequired().HasMaxLength(2000);
        builder.Property(a => a.Source).IsRequired().HasMaxLength(50);
        builder.Property(a => a.DedupKey).IsRequired().HasMaxLength(200);

        builder.Property(a => a.EntityType).HasMaxLength(50);
        builder.Property(a => a.EntityId).HasMaxLength(100);
        builder.Property(a => a.JobName).HasMaxLength(100);
        builder.Property(a => a.ProviderName).HasMaxLength(50);
        builder.Property(a => a.ResolutionNote).HasMaxLength(2000);
        builder.Property(a => a.LastError).HasMaxLength(2000);
        builder.Property(a => a.CorrelationId).HasMaxLength(128);

        builder.Property(a => a.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.FirstOccurredAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.LastOccurredAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(a => a.AcknowledgedAt).HasColumnType("timestamp with time zone");
        builder.Property(a => a.ResolvedAt).HasColumnType("timestamp with time zone");
        builder.Property(a => a.IgnoredAt).HasColumnType("timestamp with time zone");

        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => a.Severity);
        builder.HasIndex(a => a.Type);
        builder.HasIndex(a => a.Source);
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.OrderId);
        builder.HasIndex(a => a.ProviderName);
        builder.HasIndex(a => a.JobName);
        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => a.LastOccurredAt);

        // Dedup (ADR-041): no máximo UM alerta ATIVO (Open=1, Acknowledged=2) por chave.
        // Alertas terminais (Resolved/Ignored) ficam fora do índice → histórico + reopen.
        builder.HasIndex(a => a.DedupKey)
            .IsUnique()
            .HasFilter("\"Status\" IN (1, 2)")
            .HasDatabaseName("UX_OperationalAlerts_DedupKey_Active");

        builder.Ignore(a => a.DomainEvents);
    }
}
