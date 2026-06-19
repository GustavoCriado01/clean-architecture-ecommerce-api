using Store.Domain.Customers;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Customers;

public sealed class CustomerAddressTests
{
    private static Customer NewCustomer() =>
        new("Ana", new Email("ana@example.com"), "11999999999");

    private static Address Addr(string street = "Rua A", string number = "10") =>
        new(street, number, null, "Centro", "São Paulo", "SP", "01000-000", "Brasil");

    [Fact]
    public void UpdateAddress_ChangesTheStoredValue()
    {
        var c = NewCustomer();
        var id = c.AddAddress(Addr("Rua A"), isPrimary: true);

        c.UpdateAddress(id, Addr("Rua Nova", "999"));

        var updated = c.Addresses.Single(a => a.Id == id);
        updated.Address.Street.Should().Be("Rua Nova");
        updated.Address.Number.Should().Be("999");
        updated.IsPrimary.Should().BeTrue(); // editar não muda o principal
    }

    [Fact]
    public void UpdateAddress_Unknown_Throws()
    {
        var c = NewCustomer();
        var act = () => c.UpdateAddress(Guid.NewGuid(), Addr());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void RemoveAddress_NonPrimary_KeepsPrimaryUntouched()
    {
        var c = NewCustomer();
        var primary = c.AddAddress(Addr("Principal"), isPrimary: true);
        var other = c.AddAddress(Addr("Outro"), isPrimary: false);

        c.RemoveAddress(other);

        c.Addresses.Should().ContainSingle();
        c.Addresses.Single(a => a.Id == primary).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void RemoveAddress_Primary_PromotesAnotherToPrimary()
    {
        var c = NewCustomer();
        var primary = c.AddAddress(Addr("Principal"), isPrimary: true);
        c.AddAddress(Addr("Outro"), isPrimary: false);

        c.RemoveAddress(primary);

        c.Addresses.Should().ContainSingle();
        c.Addresses.Single().IsPrimary.Should().BeTrue(); // promovido automaticamente
    }

    [Fact]
    public void RemoveAddress_Last_LeavesNone()
    {
        var c = NewCustomer();
        var only = c.AddAddress(Addr("Único"), isPrimary: true);

        c.RemoveAddress(only);

        c.Addresses.Should().BeEmpty();
    }
}
