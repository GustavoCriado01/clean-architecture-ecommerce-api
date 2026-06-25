using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Admin;
using Store.Infrastructure.Persistence.Conversions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> builder)
    {
        builder.ToTable("AdminUsers");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);

        builder.Property(a => a.Email)
            .HasConversion(new EmailConverter())
            .IsRequired()
            .HasMaxLength(254);
        builder.HasIndex(a => a.Email).IsUnique();

        builder.Property(a => a.PasswordHash)
            .HasMaxLength(255);

        // Role persistida como string (ex.: "Administrator") — legível no banco e
        // estável a inserções no meio do enum.
        builder.Property(a => a.Role)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(a => a.IsActive).IsRequired();
        builder.Property(a => a.MustChangePassword).IsRequired();
        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.LastLoginAt);

        // Brute-force lockout: contador na janela + bloqueio temporário.
        builder.Property(a => a.FailedLoginAttempts).IsRequired().HasDefaultValue(0);
        builder.Property(a => a.FirstFailedLoginAt);
        builder.Property(a => a.LockoutUntil);

        // ---- 2FA / TOTP -----------------------------------------------------
        builder.Property(a => a.TwoFactorEnabled).IsRequired().HasDefaultValue(false);
        builder.Property(a => a.TwoFactorSecret).HasMaxLength(64);

        builder.HasMany(a => a.BackupCodes)
            .WithOne()
            .HasForeignKey(c => c.AdminUserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Metadata.FindNavigation(nameof(AdminUser.BackupCodes))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(a => a.HasPassword);
        builder.Ignore(a => a.DomainEvents);
    }
}
