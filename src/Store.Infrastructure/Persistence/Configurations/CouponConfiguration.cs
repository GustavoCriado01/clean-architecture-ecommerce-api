using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Coupons;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("Coupons");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        // Delete lógico (ADR-038): unicidade do code só entre não-deletados.
        builder.HasIndex(c => c.Code).IsUnique().HasFilter("\"IsDeleted\" = false");

        builder.Property(c => c.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(c => c.Value)
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(c => c.Description).HasMaxLength(500);

        builder.Property(c => c.MaxUses);
        builder.Property(c => c.CurrentUses).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        builder.Property(c => c.StartsAt).HasColumnType("timestamp with time zone");
        builder.Property(c => c.ExpiresAt).HasColumnType("timestamp with time zone");

        builder.OwnsOne(c => c.MinOrderAmount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("MinOrderAmount_Amount")
                .HasColumnType("numeric(18,2)");
            money.Property(m => m.Currency)
                .HasColumnName("MinOrderAmount_Currency")
                .HasMaxLength(3);
        });
        builder.Navigation(c => c.MinOrderAmount).IsRequired(false);

        // Delete lógico (ADR-038).
        builder.Property(c => c.IsDeleted).IsRequired().HasDefaultValue(false);
        builder.Property(c => c.DeletedAt);
        builder.Property(c => c.DeletedByAdminUserId);
        builder.Property(c => c.DeleteReason).HasMaxLength(500);
        builder.HasIndex(c => new { c.IsDeleted, c.IsActive });

        builder.Ignore(c => c.DomainEvents);
    }
}
