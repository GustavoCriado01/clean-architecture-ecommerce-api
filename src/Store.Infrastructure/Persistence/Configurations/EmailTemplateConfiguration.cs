using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Emails;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("EmailTemplates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Key).IsRequired().HasMaxLength(100);
        builder.HasIndex(t => t.Key).IsUnique();

        builder.Property(t => t.Name).IsRequired().HasMaxLength(150);
        builder.Property(t => t.Subject).IsRequired().HasMaxLength(250);
        builder.Property(t => t.HtmlBody).IsRequired();
        builder.Property(t => t.TextBody).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();
        builder.Property(t => t.CreatedAt).IsRequired();
        builder.Property(t => t.UpdatedAt).IsRequired();

        builder.Ignore(t => t.DomainEvents);
    }
}
