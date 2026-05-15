using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.ValueObjects;

public class EmailTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("USER@example.COM")]
    [InlineData("  user@example.com  ")]
    public void Constructor_ValidEmail_NormalizesToLowercaseAndTrim(string input)
    {
        new Email(input).Value.Should().Be("user@example.com");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("@no-local")]
    [InlineData("no-domain@")]
    [InlineData("user@@double.com")]
    [InlineData("user@nodot")]
    public void Constructor_InvalidEmail_Throws(string input)
    {
        var act = () => new Email(input);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_TooLong_Throws()
    {
        var local = new string('a', 250);
        var act = () => new Email($"{local}@x.io");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Equality_SameNormalizedValue_AreEqual()
    {
        new Email("USER@Example.com").Should().Be(new Email("user@example.com"));
    }
}
