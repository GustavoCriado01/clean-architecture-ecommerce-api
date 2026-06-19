using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Categories;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
        builder.Property(c => c.Slug).IsRequired().HasMaxLength(100);
        builder.Property(c => c.IsActive).IsRequired();

        // Delete lógico (ADR-038): unicidade do slug só entre não-deletados.
        builder.HasIndex(c => c.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");

        builder.Property(c => c.IsDeleted).IsRequired().HasDefaultValue(false);
        builder.Property(c => c.DeletedAt);
        builder.Property(c => c.DeletedByAdminUserId);
        builder.Property(c => c.DeleteReason).HasMaxLength(500);
        builder.HasIndex(c => new { c.IsDeleted, c.IsActive });

        builder.Ignore(c => c.DomainEvents);
    }
}
