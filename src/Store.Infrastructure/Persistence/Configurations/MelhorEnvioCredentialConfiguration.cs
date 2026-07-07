using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class MelhorEnvioCredentialConfiguration : IEntityTypeConfiguration<MelhorEnvioCredential>
{
    public void Configure(EntityTypeBuilder<MelhorEnvioCredential> builder)
    {
        builder.ToTable("MelhorEnvioCredentials");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        // Envelopes cifrados (base64) — podem ser longos; sem limite rígido.
        builder.Property(c => c.AccessTokenCipher).IsRequired();
        builder.Property(c => c.RefreshTokenCipher).IsRequired();

        builder.Property(c => c.TokenType).IsRequired().HasMaxLength(40);
        builder.Property(c => c.AccessTokenExpiresAt).IsRequired();
        builder.Property(c => c.RefreshTokenExpiresAt).IsRequired();
        builder.Property(c => c.Scope).HasMaxLength(1000);
        builder.Property(c => c.Sandbox).IsRequired();

        builder.Property(c => c.AccountName).HasMaxLength(200);
        builder.Property(c => c.AccountEmail).HasMaxLength(200);

        builder.Property(c => c.ConnectedAt).IsRequired();
        builder.Property(c => c.LastRefreshedAt);
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();

        builder.Ignore(c => c.DomainEvents);
    }
}
