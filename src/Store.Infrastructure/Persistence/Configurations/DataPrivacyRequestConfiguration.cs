using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Store.Domain.Privacy;

namespace Store.Infrastructure.Persistence.Configurations;

internal sealed class DataPrivacyRequestConfiguration : IEntityTypeConfiguration<DataPrivacyRequest>
{
    public void Configure(EntityTypeBuilder<DataPrivacyRequest> builder)
    {
        builder.ToTable("DataPrivacyRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.CustomerId).IsRequired();
        builder.Property(r => r.RequestedByCustomerId).IsRequired();
        builder.Property(r => r.Type).HasConversion<int>().IsRequired();
        builder.Property(r => r.Status).HasConversion<int>().IsRequired();

        builder.Property(r => r.RequestedAt).IsRequired();
        builder.Property(r => r.ProcessedAt);
        builder.Property(r => r.ProcessedByAdminUserId);
        builder.Property(r => r.RejectionReason).HasMaxLength(1000);
        builder.Property(r => r.Notes).HasMaxLength(2000);

        builder.Property(r => r.CustomerNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(r => r.CustomerEmailSnapshot).IsRequired().HasMaxLength(254);
        builder.Property(r => r.MetadataJson);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.UpdatedAt).IsRequired();

        builder.HasIndex(r => r.CustomerId);
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.Type);
        builder.HasIndex(r => r.CreatedAt);

        // No máximo UMA solicitação pendente por cliente (idempotência da abertura).
        builder.HasIndex(r => r.CustomerId)
            .IsUnique()
            .HasDatabaseName("UX_DataPrivacyRequests_Customer_Pending")
            .HasFilter("\"Status\" = 1"); // 1 = Pending

        builder.Ignore(r => r.IsPending);
        builder.Ignore(r => r.DomainEvents);
    }
}
