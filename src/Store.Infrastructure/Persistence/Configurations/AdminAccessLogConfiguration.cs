using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Admin;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class AdminAccessLogConfiguration : IEntityTypeConfiguration<AdminAccessLog>
{
    public void Configure(EntityTypeBuilder<AdminAccessLog> builder)
    {
        builder.ToTable("AdminAccessLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Event)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(a => a.AdminUserId);
        builder.Property(a => a.EmailAttempted).HasMaxLength(254);
        builder.Property(a => a.IpAddress).HasMaxLength(64);
        builder.Property(a => a.UserAgent).HasMaxLength(512);
        builder.Property(a => a.ReasonCode).HasMaxLength(64);
        builder.Property(a => a.Path).HasMaxLength(256);
        builder.Property(a => a.CorrelationId).HasMaxLength(128);
        builder.Property(a => a.CreatedAt).IsRequired();

        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => a.Event);
        builder.HasIndex(a => a.AdminUserId);

        builder.Ignore(a => a.DomainEvents);
    }
}
