using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.ValueObjects;

public class MoneyTests
{
    [Fact]
    public void Constructor_DefaultsToBRL()
    {
        var money = new Money(10m);
        money.Amount.Should().Be(10m);
        money.Currency.Should().Be("BRL");
    }

    [Fact]
    public void Constructor_NormalizesCurrencyToUppercase()
    {
        new Money(10m, "usd").Currency.Should().Be("USD");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("BR")]
    [InlineData("BRLL")]
    public void Constructor_InvalidCurrency_Throws(string currency)
    {
        var act = () => new Money(10m, currency);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Equality_SameAmountAndCurrency_AreEqual()
    {
        new Money(10m, "BRL").Should().Be(new Money(10m, "BRL"));
    }

    [Fact]
    public void Equality_DifferentCurrency_AreNotEqual()
    {
        new Money(10m, "BRL").Should().NotBe(new Money(10m, "USD"));
    }

    [Fact]
    public void Add_SameCurrency_ReturnsSum()
    {
        new Money(10m).Add(new Money(5m)).Should().Be(new Money(15m));
    }

    [Fact]
    public void Add_DifferentCurrencies_Throws()
    {
        var act = () => new Money(10m, "BRL").Add(new Money(5m, "USD"));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Subtract_SameCurrency_ReturnsDifference()
    {
        new Money(10m).Subtract(new Money(3m)).Should().Be(new Money(7m));
    }

    [Fact]
    public void Multiply_ByInteger_ReturnsScaled()
    {
        new Money(2.5m).Multiply(4).Should().Be(new Money(10m));
    }

    [Fact]
    public void Zero_ReturnsZeroOfGivenCurrency()
    {
        var zero = Money.Zero("USD");
        zero.Amount.Should().Be(0m);
        zero.Currency.Should().Be("USD");
        zero.IsZero.Should().BeTrue();
    }

    [Fact]
    public void Comparison_SameCurrency_Works()
    {
        (new Money(10m) > new Money(5m)).Should().BeTrue();
        (new Money(10m) >= new Money(10m)).Should().BeTrue();
        (new Money(5m) < new Money(10m)).Should().BeTrue();
        (new Money(5m) <= new Money(5m)).Should().BeTrue();
    }

    [Fact]
    public void Comparison_DifferentCurrencies_Throws()
    {
        var act = () => _ = new Money(10m, "BRL") > new Money(5m, "USD");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void IsNegative_AndIsPositive_ReflectAmount()
    {
        new Money(-1m).IsNegative.Should().BeTrue();
        new Money(1m).IsPositive.Should().BeTrue();
        Money.Zero().IsZero.Should().BeTrue();
    }
}
