using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Newsletter;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class NewsletterSubscriberConfiguration : IEntityTypeConfiguration<NewsletterSubscriber>
{
    public void Configure(EntityTypeBuilder<NewsletterSubscriber> builder)
    {
        builder.ToTable("NewsletterSubscribers");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Email).IsRequired().HasMaxLength(200);
        builder.HasIndex(s => s.Email).IsUnique();

        builder.Property(s => s.Source).HasMaxLength(50);
        builder.Property(s => s.WelcomeCouponCode).HasMaxLength(50);
        builder.Property(s => s.CreatedAt).IsRequired();

        builder.Ignore(s => s.DomainEvents);
    }
}
