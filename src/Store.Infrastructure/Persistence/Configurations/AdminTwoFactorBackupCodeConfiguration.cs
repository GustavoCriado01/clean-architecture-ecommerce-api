using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Admin;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class AdminTwoFactorBackupCodeConfiguration : IEntityTypeConfiguration<AdminTwoFactorBackupCode>
{
    public void Configure(EntityTypeBuilder<AdminTwoFactorBackupCode> builder)
    {
        builder.ToTable("AdminTwoFactorBackupCodes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.AdminUserId).IsRequired();
        builder.Property(c => c.CodeHash).IsRequired().HasMaxLength(255);
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UsedAt);

        builder.HasIndex(c => c.AdminUserId);

        builder.Ignore(c => c.IsUsed);
        builder.Ignore(c => c.DomainEvents);
    }
}
