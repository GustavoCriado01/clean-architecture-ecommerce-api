using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Reviews;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class ProductReviewConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.ToTable("ProductReviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.ProductId).IsRequired();
        builder.Property(r => r.CustomerId).IsRequired();
        builder.Property(r => r.CustomerName).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Rating).IsRequired();
        builder.Property(r => r.Comment).IsRequired().HasMaxLength(1000);
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();
        builder.Property(r => r.AdminReply).HasMaxLength(1000);
        builder.Property(r => r.AdminReplyAt);
        builder.Property(r => r.AdminLoved).IsRequired().HasDefaultValue(false);
        builder.Property(r => r.AdminResolved).IsRequired().HasDefaultValue(false);

        // Um cliente avalia cada produto no máximo uma vez.
        builder.HasIndex(r => new { r.ProductId, r.CustomerId }).IsUnique();
        builder.HasIndex(r => r.ProductId);

        builder.Ignore(r => r.DomainEvents);
    }
}

internal sealed class ProductReviewReactionConfiguration : IEntityTypeConfiguration<ProductReviewReaction>
{
    public void Configure(EntityTypeBuilder<ProductReviewReaction> builder)
    {
        builder.ToTable("ProductReviewReactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ReviewId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.ReviewId, x.CustomerId }).IsUnique();

        builder.Ignore(x => x.DomainEvents);
    }
}
