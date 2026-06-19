using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Configurations;

/// <summary>
/// Mapeamento EF do <see cref="SavedPaymentMethod"/>.
///
/// <para>
/// <b>Garantia de schema (ADR-020)</b>: este Configuration <b>NÃO declara</b> e o
/// schema <b>NÃO contém</b> colunas com prefixo <c>Encrypted</c>, <c>Cvv</c>,
/// <c>Cardumber</c> ou <c>Pan</c>. O integration test
/// <c>PaymentMethodsEndpoints_*_Column_Does_Not_Exist</c> verifica via
/// <c>information_schema.columns</c> em cada execução para evitar regresso.
/// </para>
/// </summary>
internal sealed class SavedPaymentMethodConfiguration : IEntityTypeConfiguration<SavedPaymentMethod>
{
    public void Configure(EntityTypeBuilder<SavedPaymentMethod> builder)
    {
        builder.ToTable("SavedPaymentMethods");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.CustomerId).IsRequired();

        builder.Property(s => s.Brand)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(s => s.CardholderName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(s => s.AliasToken)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(s => s.Last4Digits)
            .IsRequired()
            .HasMaxLength(4)
            .IsFixedLength();

        builder.Property(s => s.ExpirationMonth).HasColumnType("smallint").IsRequired();
        builder.Property(s => s.ExpirationYear).HasColumnType("smallint").IsRequired();
        builder.Property(s => s.IsDefault).IsRequired();

        builder.Property(s => s.CreatedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(s => s.UpdatedAt).HasColumnType("timestamp with time zone").IsRequired();

        // FK lógica para Customer com ON DELETE CASCADE — cartão segue o cliente.
        builder.HasOne<Store.Domain.Customers.Customer>()
            .WithMany()
            .HasForeignKey(s => s.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Índice de busca rápida por dono.
        builder.HasIndex(s => s.CustomerId)
            .HasDatabaseName("IX_SavedPaymentMethods_CustomerId");

        // Único default por cliente — índice único parcial PostgreSQL.
        builder.HasIndex(s => new { s.CustomerId, s.IsDefault })
            .HasDatabaseName("UX_SavedPaymentMethods_CustomerId_Default")
            .IsUnique()
            .HasFilter("\"IsDefault\" = true");

        builder.Ignore(s => s.DomainEvents);
    }
}
