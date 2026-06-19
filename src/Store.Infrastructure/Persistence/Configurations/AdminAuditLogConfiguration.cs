using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Auditing;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
    public void Configure(EntityTypeBuilder<AdminAuditLog> builder)
    {
        builder.ToTable("AdminAuditLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.CreatedAt).IsRequired();

        builder.Property(a => a.AdminUserId).IsRequired();
        builder.Property(a => a.AdminUserNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(a => a.AdminUserEmailSnapshot).IsRequired().HasMaxLength(254);
        builder.Property(a => a.AdminRoleSnapshot).HasConversion<string>().IsRequired().HasMaxLength(32);

        builder.Property(a => a.Action).HasConversion<string>().IsRequired().HasMaxLength(48);
        builder.Property(a => a.EntityType).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(a => a.EntityId).HasMaxLength(200);
        builder.Property(a => a.EntityDisplayNameSnapshot).HasMaxLength(400);

        builder.Property(a => a.Description).IsRequired().HasMaxLength(1000);

        // JSON payloads em jsonb (Postgres) — consultáveis e compactos.
        builder.Property(a => a.BeforeJson).HasColumnType("jsonb");
        builder.Property(a => a.AfterJson).HasColumnType("jsonb");
        builder.Property(a => a.MetadataJson).HasColumnType("jsonb");

        builder.Property(a => a.IpAddress).HasMaxLength(45);
        builder.Property(a => a.UserAgent).HasMaxLength(512);
        builder.Property(a => a.CorrelationId).HasMaxLength(64);

        // Índices para os filtros da tela.
        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => a.AdminUserId);
        builder.HasIndex(a => a.Action);
        builder.HasIndex(a => a.EntityType);
        builder.HasIndex(a => new { a.EntityType, a.EntityId });

        builder.Ignore(a => a.DomainEvents);
    }
}
