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
        builder.HasIndex(c => c.Email).IsUnique();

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
