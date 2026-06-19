using Store.Domain.Exceptions;
using Store.Domain.Payments;

namespace Store.UnitTests.Domain.Payments;

public sealed class SavedPaymentMethodTests
{
    private static readonly DateTime Now = new(2026, 5, 25, 12, 0, 0, DateTimeKind.Utc);

    private static SavedPaymentMethod New(
        Guid? customerId = null,
        string brand = CardBrand.Visa,
        string cardholderName = "Cliente Teste",
        string aliasToken = "tok_fake_abc",
        string last4 = "1234",
        int month = 12,
        int year = 2030,
        bool isDefault = false) =>
        new(
            customerId ?? Guid.NewGuid(),
            brand,
            cardholderName,
            aliasToken,
            last4,
            month,
            year,
            isDefault,
            Now);

    [Fact]
    public void Constructor_Valid_BuildsAggregate()
    {
        var m = New();
        m.Brand.Should().Be(CardBrand.Visa);
        m.Last4Digits.Should().Be("1234");
        m.AliasToken.Should().Be("tok_fake_abc");
        m.IsDefault.Should().BeFalse();
        m.CreatedAt.Should().Be(Now);
        m.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public void Constructor_EmptyCustomerId_Throws()
    {
        var act = () => New(customerId: Guid.Empty);
        act.Should().Throw<DomainException>().WithMessage("*CustomerId*");
    }

    [Fact]
    public void Constructor_EmptyBrand_Throws()
    {
        var act = () => New(brand: "");
        act.Should().Throw<DomainException>().WithMessage("*Brand*");
    }

    [Fact]
    public void Constructor_EmptyAliasToken_Throws()
    {
        var act = () => New(aliasToken: "");
        act.Should().Throw<DomainException>().WithMessage("*AliasToken*");
    }

    [Theory]
    [InlineData("12")]    // muito curto
    [InlineData("12345")] // muito longo
    [InlineData("abcd")]  // não-dígitos
    [InlineData("")]
    public void Constructor_InvalidLast4_Throws(string last4)
    {
        var act = () => New(last4: last4);
        act.Should().Throw<DomainException>().WithMessage("*Last4Digits*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void Constructor_InvalidMonth_Throws(int month)
    {
        var act = () => New(month: month);
        act.Should().Throw<DomainException>().WithMessage("*Mês*");
    }

    [Fact]
    public void Constructor_PastYear_Throws()
    {
        // current year via Now = 2026
        var act = () => New(year: 2025);
        act.Should().Throw<DomainException>().WithMessage("*Ano*");
    }

    [Fact]
    public void MarkAsDefault_UpdatesFlagAndTimestamp()
    {
        var m = New();
        var later = Now.AddMinutes(5);

        m.MarkAsDefault(later);

        m.IsDefault.Should().BeTrue();
        m.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void UnmarkDefault_OnlyTouchesUpdatedAtIfFlipped()
    {
        var m = New(isDefault: true);
        var later = Now.AddMinutes(10);

        m.UnmarkDefault(later);

        m.IsDefault.Should().BeFalse();
        m.UpdatedAt.Should().Be(later);
    }

    [Fact]
    public void IsExpired_PastMonth_True()
    {
        var m = New(month: 1, year: 2026);
        m.IsExpired(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc)).Should().BeTrue();
    }

    [Fact]
    public void IsExpired_FutureMonth_False()
    {
        var m = New(month: 12, year: 2030);
        m.IsExpired(Now).Should().BeFalse();
    }
}
