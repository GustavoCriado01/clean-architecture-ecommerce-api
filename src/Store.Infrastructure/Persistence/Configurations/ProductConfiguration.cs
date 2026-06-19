using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Products;
using Store.Infrastructure.Persistence.Conversions;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        // Controle de concorrência otimista (ADR-044): usa a coluna de sistema xmin do
        // PostgreSQL como token. Protege o estoque contra "lost update" — ex.: ajuste
        // manual gravado sobre um saldo já alterado por um consumo/checkout concorrente.
        // É coluna de sistema já existente, então NÃO gera coluna na migration (o
        // provider Npgsql trata xmin de forma especial). UseXminAsConcurrencyToken está
        // marcado obsoleto, mas é a forma correta de mapear o token sem alterar o schema.
#pragma warning disable CS0618 // mapeamento de xmin como token de concorrência (sem schema change)
        builder.UseXminAsConcurrencyToken();
#pragma warning restore CS0618

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).IsRequired().HasMaxLength(2000);
        builder.Property(p => p.Stock).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.CategoryId).IsRequired();

        builder.Property(p => p.Sku)
            .HasConversion(new SkuConverter())
            .IsRequired()
            .HasMaxLength(32);
        // Delete lógico (ADR-038): unicidade só entre não-deletados, para permitir
        // reaproveitar o SKU após remoção. Índice único parcial (PostgreSQL).
        builder.HasIndex(p => p.Sku).IsUnique().HasFilter("\"IsDeleted\" = false");

        builder.OwnsOne(p => p.Price, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("Price_Amount")
                .HasColumnType("numeric(18,2)")
                .IsRequired();
            money.Property(m => m.Currency)
                .HasColumnName("Price_Currency")
                .HasMaxLength(3)
                .IsRequired();
        });
        builder.Navigation(p => p.Price).IsRequired();

        builder.OwnsOne(p => p.PromotionalPrice, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("PromotionalPrice_Amount")
                .HasColumnType("numeric(18,2)");
            money.Property(m => m.Currency)
                .HasColumnName("PromotionalPrice_Currency")
                .HasMaxLength(3);
        });
        builder.Navigation(p => p.PromotionalPrice).IsRequired(false);

        builder.HasIndex(p => p.CategoryId);

        // Delete lógico (ADR-038).
        builder.Property(p => p.IsDeleted).IsRequired().HasDefaultValue(false);
        builder.Property(p => p.DeletedAt);
        builder.Property(p => p.DeletedByAdminUserId);
        builder.Property(p => p.DeleteReason).HasMaxLength(500);
        // Listagens públicas/admin filtram por estado; cobre os predicados comuns.
        builder.HasIndex(p => new { p.IsDeleted, p.IsActive, p.CategoryId });

        builder.HasMany(p => p.Images)
            .WithOne()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Metadata
            .FindNavigation(nameof(Product.Images))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(p => p.EffectivePrice);
        builder.Ignore(p => p.MainImage);
        builder.Ignore(p => p.DomainEvents);
    }
}
