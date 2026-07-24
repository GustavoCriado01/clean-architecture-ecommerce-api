using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Customers;
using Store.Infrastructure.Persistence.Conversions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);

        builder.Property(c => c.Email)
            .HasConversion(new EmailConverter())
            .IsRequired()
            .HasMaxLength(254);
        // Delete lógico (ADR-038): unicidade do e-mail só entre não-deletados, para
        // permitir novo cadastro com o mesmo e-mail após remoção do cliente.
        builder.HasIndex(c => c.Email).IsUnique().HasFilter("\"IsDeleted\" = false");

        // Telefone opcional (débito técnico — telefone nullable). A coluna deixa de
        // ser NOT NULL e não tem mais defaultValue "": ausência é representada por NULL.
        // Formato continua validado no domínio (SetPhone) quando preenchido.
        builder.Property(c => c.Phone)
            .HasMaxLength(20);

        // Perfil fiscal opcional (ADR-037). LGPD: não exposto em endpoints públicos.
        builder.Property(c => c.Document).HasMaxLength(40);
        builder.Property(c => c.Type).HasConversion<int?>();

        builder.Property(c => c.Role)
            .IsRequired()
            .HasMaxLength(16)
            .HasDefaultValue(Customer.DefaultRole);

        builder.Property(c => c.PasswordHash)
            .HasMaxLength(255);

        // Default no banco garante backfill de linhas existentes com a data da
        // migração (evita que clientes antigos fiquem "criados em 0001" e sejam
        // bloqueados retroativamente). Em inserts novos, o ctor define o valor.
        builder.Property(c => c.CreatedAt).IsRequired().HasDefaultValueSql("now()");
        // Opt-in de marketing (LGPD). Default no banco = true para backfill de
        // clientes existentes; inserts novos definem via construtor do agregado.
        builder.Property(c => c.AcceptsMarketingEmails).IsRequired().HasDefaultValue(true);
        builder.Property(c => c.EmailConfirmedAt);
        builder.Property(c => c.EmailConfirmationCode).HasMaxLength(10);
        builder.Property(c => c.EmailConfirmationCodeExpiresAt);
        builder.Property(c => c.EmailConfirmationSentAt);

        // BUGFIX SPRINT — recuperação de senha.
        builder.Property(c => c.PasswordResetCode).HasMaxLength(10);
        builder.Property(c => c.PasswordResetCodeExpiresAt);

        // Delete lógico (ADR-038). Não é anonimização LGPD.
        builder.Property(c => c.IsDeleted).IsRequired().HasDefaultValue(false);
        builder.Property(c => c.DeletedAt);
        builder.Property(c => c.DeletedByAdminUserId);
        builder.Property(c => c.DeleteReason).HasMaxLength(500);
        builder.HasIndex(c => c.IsDeleted);

        // LGPD / Privacidade (ADR-045). Anonimização ≠ soft delete.
        builder.Property(c => c.IsAnonymized).IsRequired().HasDefaultValue(false);
        builder.Property(c => c.AnonymizedAt);
        builder.Property(c => c.AnonymizationReason).HasMaxLength(500);
        builder.Property(c => c.DeletionRequestedAt);
        builder.Property(c => c.TermsAcceptedAt);
        builder.Property(c => c.TermsVersion).HasMaxLength(40);
        builder.Property(c => c.PrivacyPolicyAcceptedAt);
        builder.Property(c => c.PrivacyPolicyVersion).HasMaxLength(40);
        builder.Property(c => c.MarketingConsentAcceptedAt);
        builder.HasIndex(c => c.IsAnonymized);

        builder.Ignore(c => c.CanLogin);
        builder.Ignore(c => c.HasPendingDeletionRequest);

        builder.Ignore(c => c.HasPassword);
        builder.Ignore(c => c.IsEmailConfirmed);
        builder.Ignore(c => c.EmailConfirmationResendAvailableAt);

        builder.OwnsMany(c => c.Addresses, addresses =>
        {
            addresses.ToTable("CustomerAddresses");
            addresses.WithOwner().HasForeignKey("CustomerId");
            addresses.HasKey(a => a.Id);
            addresses.Property(a => a.Id).ValueGeneratedNever();
            addresses.Property(a => a.IsPrimary).IsRequired();

            addresses.OwnsOne(a => a.Address, address =>
            {
                address.Property(p => p.Street).HasColumnName("Street").IsRequired().HasMaxLength(200);
                address.Property(p => p.Number).HasColumnName("Number").IsRequired().HasMaxLength(20);
                address.Property(p => p.Complement).HasColumnName("Complement").HasMaxLength(100);
                address.Property(p => p.Neighborhood).HasColumnName("Neighborhood").IsRequired().HasMaxLength(100);
                address.Property(p => p.City).HasColumnName("City").IsRequired().HasMaxLength(100);
                address.Property(p => p.State).HasColumnName("State").IsRequired().HasMaxLength(50);
                address.Property(p => p.ZipCode).HasColumnName("ZipCode").IsRequired().HasMaxLength(20);
                address.Property(p => p.Country).HasColumnName("Country").IsRequired().HasMaxLength(50);
            });
            addresses.Navigation(a => a.Address).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(Customer.Addresses))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.DomainEvents);
    }
}
