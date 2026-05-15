using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.ValueObjects;

public class AddressTests
{
    private static Address Sample(string? street = "Rua A", string? number = "100",
                                  string? neighborhood = "Centro", string? city = "São Paulo",
                                  string? state = "SP", string? zip = "01000-000",
                                  string? country = "Brasil", string? complement = "Apto 1")
        => new(street!, number!, complement, neighborhood!, city!, state!, zip!, country!);

    [Fact]
    public void Constructor_ValidFields_Builds()
    {
        var address = Sample();
        address.Street.Should().Be("Rua A");
        address.City.Should().Be("São Paulo");
        address.Complement.Should().Be("Apto 1");
    }

    [Fact]
    public void Constructor_BlankComplement_IsNull()
    {
        Sample(complement: "   ").Complement.Should().BeNull();
    }

    [Theory]
    [InlineData("street")]
    [InlineData("number")]
    [InlineData("neighborhood")]
    [InlineData("city")]
    [InlineData("state")]
    [InlineData("zip")]
    [InlineData("country")]
    public void Constructor_RequiredFieldMissing_Throws(string field)
    {
        var act = () => Sample(
            street: field == "street" ? "" : "Rua A",
            number: field == "number" ? "" : "100",
            neighborhood: field == "neighborhood" ? "" : "Centro",
            city: field == "city" ? "" : "São Paulo",
            state: field == "state" ? "" : "SP",
            zip: field == "zip" ? "" : "01000-000",
            country: field == "country" ? "" : "Brasil");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Equality_AllFieldsEqual_AreEqual()
    {
        Sample().Should().Be(Sample());
    }

    [Fact]
    public void Equality_DifferentField_AreNotEqual()
    {
        Sample().Should().NotBe(Sample(city: "Rio de Janeiro"));
    }
}
