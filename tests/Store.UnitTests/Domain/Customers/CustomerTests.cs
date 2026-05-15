using Store.Domain.Exceptions;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Customers;

public class CustomerTests
{
    [Fact]
    public void Constructor_Valid_BuildsCustomer()
    {
        var c = SampleCustomer();
        c.Name.Should().Be("Ana Silva");
        c.Email.Value.Should().Be("ana@example.com");
        c.Addresses.Should().BeEmpty();
    }

    [Fact]
    public void AddAddress_AsPrimary_StoresAndMarks()
    {
        var c = SampleCustomer();
        var id = c.AddAddress(SampleAddress(), isPrimary: true);
        c.Addresses.Should().ContainSingle(a => a.Id == id && a.IsPrimary);
    }

    [Fact]
    public void AddAddress_SecondPrimary_DemotesPrevious()
    {
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: true);

        c.Addresses.Single(a => a.Id == first).IsPrimary.Should().BeFalse();
        c.Addresses.Single(a => a.Id == second).IsPrimary.Should().BeTrue();
        c.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }

    [Fact]
    public void MarkAddressAsPrimary_DemotesOthers()
    {
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: false);

        c.MarkAddressAsPrimary(second);

        c.Addresses.Single(a => a.Id == first).IsPrimary.Should().BeFalse();
        c.Addresses.Single(a => a.Id == second).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void RemoveAddress_RemovesAndDoesNotAutoPromote()
    {
        var c = SampleCustomer();
        var first = c.AddAddress(SampleAddress(), isPrimary: true);
        var second = c.AddAddress(SampleAddress(), isPrimary: false);

        c.RemoveAddress(first);

        c.Addresses.Should().ContainSingle().Which.Id.Should().Be(second);
        c.Addresses.Count(a => a.IsPrimary).Should().Be(0);
    }

    [Fact]
    public void RemoveAddress_NotFound_Throws()
    {
        var c = SampleCustomer();
        var act = () => c.RemoveAddress(Guid.NewGuid());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void AtMostOnePrimary_IsAlwaysHeld()
    {
        var c = SampleCustomer();
        c.AddAddress(SampleAddress(), isPrimary: true);
        c.AddAddress(SampleAddress(), isPrimary: true);
        c.AddAddress(SampleAddress(), isPrimary: false);

        c.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }
}
