using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Emails;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class EmailLogConfiguration : IEntityTypeConfiguration<EmailLog>
{
    public void Configure(EntityTypeBuilder<EmailLog> builder)
    {
        builder.ToTable("EmailLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        builder.Property(l => l.TemplateKey).IsRequired().HasMaxLength(100);
        builder.Property(l => l.ToEmail).IsRequired().HasMaxLength(254);
        builder.Property(l => l.Subject).IsRequired().HasMaxLength(250);
        builder.Property(l => l.Provider).IsRequired().HasMaxLength(50);
        builder.Property(l => l.PayloadJson).IsRequired();

        builder.Property(l => l.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(l => l.ProviderMessageId).HasMaxLength(200);
        builder.Property(l => l.ErrorMessage).HasMaxLength(2000);
        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.SentAt);
        builder.Property(l => l.FailedAt);
        builder.Property(l => l.RetryCount).IsRequired();
        builder.Property(l => l.CorrelationId).HasMaxLength(100);
        // Dedup de e-mail (ADR-039).
        builder.Property(l => l.DedupeKey).HasMaxLength(200);

        builder.HasIndex(l => l.Status);
        builder.HasIndex(l => l.CreatedAt);
        builder.HasIndex(l => l.CorrelationId);
        // ADR-040: dedup de e-mail garantido no banco (único quando há chave).
        builder.HasIndex(l => l.DedupeKey).IsUnique().HasFilter("\"DedupeKey\" IS NOT NULL");

        builder.Ignore(l => l.DomainEvents);
    }
}
