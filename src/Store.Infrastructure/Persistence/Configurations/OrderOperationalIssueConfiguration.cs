using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class OrderOperationalIssueConfiguration : IEntityTypeConfiguration<OrderOperationalIssue>
{
    public void Configure(EntityTypeBuilder<OrderOperationalIssue> builder)
    {
        builder.ToTable("OrderOperationalIssues");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.OrderId).IsRequired();
        builder.Property(i => i.PaymentId);
        builder.Property(i => i.ShipmentId);

        builder.Property(i => i.IssueType).HasConversion<int>().IsRequired();
        builder.Property(i => i.Status).HasConversion<int>().IsRequired();
        builder.Property(i => i.Severity).HasConversion<int>().IsRequired();

        builder.Property(i => i.Description).IsRequired().HasMaxLength(2000);
        builder.Property(i => i.Resolution).HasMaxLength(2000);
        builder.Property(i => i.CorrelationId).HasMaxLength(128);
        builder.Property(i => i.MetadataJson).HasColumnType("jsonb");
        builder.Property(i => i.LastError).HasMaxLength(2000);
        builder.Property(i => i.RetryCount).IsRequired();

        builder.Property(i => i.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(i => i.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(i => i.ResolvedAt).HasColumnType("timestamp with time zone");
        builder.Property(i => i.ResolvedByAdminUserId);

        // Consultas quentes da operação: fila por status/severidade, dedup por
        // (pedido, tipo) e listagem por pedido.
        builder.HasIndex(i => new { i.Status, i.Severity });
        builder.HasIndex(i => new { i.OrderId, i.IssueType });
        builder.HasIndex(i => i.IssueType);
        builder.HasIndex(i => i.CreatedAt);

        builder.Ignore(i => i.DomainEvents);
    }
}
