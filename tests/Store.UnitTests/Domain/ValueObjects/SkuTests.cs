using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.ValueObjects;

public class SkuTests
{
    [Theory]
    [InlineData("ABC-123", "ABC-123")]
    [InlineData("abc-123", "ABC-123")]
    [InlineData("  abc-123  ", "ABC-123")]
    [InlineData("PROD1", "PROD1")]
    public void Constructor_ValidSku_NormalizesToUpperAndTrim(string input, string expected)
    {
        new Sku(input).Value.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    [InlineData("ABC@123")]
    [InlineData("ABC 123")]
    [InlineData("ABC--123")]
    [InlineData("-ABC")]
    [InlineData("ABC-")]
    public void Constructor_InvalidSku_Throws(string input)
    {
        var act = () => new Sku(input);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_TooLong_Throws()
    {
        var act = () => new Sku(new string('A', 33));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Equality_SameNormalizedValue_AreEqual()
    {
        new Sku("abc-1").Should().Be(new Sku("ABC-1"));
    }
}
