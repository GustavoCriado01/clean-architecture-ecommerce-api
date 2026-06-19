using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Idempotency;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Scope).IsRequired().HasMaxLength(50);
        builder.Property(r => r.Key).IsRequired().HasMaxLength(200);
        builder.Property(r => r.RequestHash).HasMaxLength(128);

        builder.Property(r => r.Status).HasConversion<int>().IsRequired();

        builder.Property(r => r.ResponseReferenceType).HasMaxLength(50);
        builder.Property(r => r.ResponseReferenceId);

        builder.Property(r => r.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.ExpiresAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(r => r.CompletedAt).HasColumnType("timestamp with time zone");
        builder.Property(r => r.MetadataJson);

        // Idempotência: (Scope, Key) é único — arbitra corridas (ADR-040).
        builder.HasIndex(r => new { r.Scope, r.Key }).IsUnique();
        builder.HasIndex(r => r.ExpiresAt);

        builder.Ignore(r => r.DomainEvents);
    }
}
