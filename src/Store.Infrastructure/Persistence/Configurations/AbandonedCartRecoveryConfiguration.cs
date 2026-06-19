using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Carts;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class AbandonedCartRecoveryConfiguration : IEntityTypeConfiguration<AbandonedCartRecovery>
{
    public void Configure(EntityTypeBuilder<AbandonedCartRecovery> builder)
    {
        builder.ToTable("AbandonedCartRecoveries");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.CartId).IsRequired();
        // Nesta v1, no máximo 1 recuperação por carrinho. O índice ÚNICO é também
        // a barreira contra duplicidade em execuções concorrentes do Worker.
        builder.HasIndex(r => r.CartId).IsUnique();

        builder.Property(r => r.CustomerId).IsRequired();
        builder.HasIndex(r => r.CustomerId);

        builder.Property(r => r.Email).IsRequired().HasMaxLength(254);

        builder.Property(r => r.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Property(r => r.TokenHash).IsRequired().HasMaxLength(64);
        // Lookup do link de recuperação é sempre pelo hash do token.
        builder.HasIndex(r => r.TokenHash).IsUnique();

        builder.Property(r => r.ExpiresAt).IsRequired();
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();
        builder.Property(r => r.SentAt);
        builder.Property(r => r.ClickedAt);
        builder.Property(r => r.RecoveredAt);
        builder.Property(r => r.RecoveredOrderId);
        builder.Property(r => r.AttemptCount).IsRequired();
        builder.Property(r => r.LastAttemptAt);
        builder.Property(r => r.FailureReason).HasMaxLength(500);

        builder.Ignore(r => r.DomainEvents);
    }
}
