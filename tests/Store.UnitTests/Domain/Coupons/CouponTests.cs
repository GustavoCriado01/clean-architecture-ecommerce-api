using Store.Domain.Coupons;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Coupons;

public class CouponTests
{
    [Fact]
    public void Constructor_PercentageOver100_Throws()
    {
        var act = () => new Coupon("X", CouponType.Percentage, 150m);
        act.Should().Throw<DomainException>();
    }

    // ADR-044 — percentual deve estar entre 1 e 100 (zero não desconta nada).
    [Fact]
    public void Constructor_PercentageZero_Throws()
    {
        var act = () => new Coupon("X", CouponType.Percentage, 0m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_FixedNonPositive_Throws()
    {
        var act = () => new Coupon("X", CouponType.FixedAmount, 0m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_NormalizesCodeToUpper()
    {
        var c = new Coupon("promo10", CouponType.Percentage, 10m);
        c.Code.Should().Be("PROMO10");
    }

    [Fact]
    public void Constructor_MaxUsesNonPositive_Throws()
    {
        var act = () => new Coupon("X", CouponType.Percentage, 10m, maxUses: 0);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnsureCanBeUsed_Inactive_Throws()
    {
        var c = PercentageCoupon();
        c.Deactivate();
        var act = () => c.EnsureCanBeUsed(new Money(100m));
        act.Should().Throw<InvalidCouponException>();
    }

    [Fact]
    public void EnsureCanBeUsed_Expired_Throws()
    {
        var c = PercentageCoupon(expiresAt: DateTime.UtcNow.AddDays(-1));
        var act = () => c.EnsureCanBeUsed(new Money(100m));
        act.Should().Throw<InvalidCouponException>();
    }

    [Fact]
    public void EnsureCanBeUsed_BelowMinimum_Throws()
    {
        var c = PercentageCoupon(minOrder: new Money(100m));
        var act = () => c.EnsureCanBeUsed(new Money(50m));
        act.Should().Throw<InvalidCouponException>();
    }

    [Fact]
    public void EnsureCanBeUsed_MaxReached_Throws()
    {
        var c = PercentageCoupon(maxUses: 1);
        c.Use(new Money(100m));
        var act = () => c.EnsureCanBeUsed(new Money(100m));
        act.Should().Throw<InvalidCouponException>();
    }

    [Fact]
    public void CalculateDiscount_Percentage_AppliesToSubtotal()
    {
        var c = PercentageCoupon(percent: 15m);
        c.CalculateDiscount(new Money(100m)).Should().Be(new Money(15m));
    }

    [Fact]
    public void CalculateDiscount_FixedAmount_ReturnsValueInSubtotalCurrency()
    {
        var c = FixedCoupon(amount: 25m);
        c.CalculateDiscount(new Money(100m)).Should().Be(new Money(25m));
    }

    [Fact]
    public void CalculateDiscount_FixedExceedsSubtotal_CapsAtSubtotal()
    {
        var c = FixedCoupon(amount: 200m);
        c.CalculateDiscount(new Money(100m)).Should().Be(new Money(100m));
    }

    // BUGFIX SPRINT — bug 4: garantir Total = Subtotal + Frete − Desconto e que
    // Desconto nunca passe do permitido pelo cupom. Cobre os 4 cenários pedidos.
    [Fact]
    public void CalculateDiscount_FixedEqualsSubtotal_ReturnsSubtotal()
    {
        var c = FixedCoupon(amount: 100m);
        c.CalculateDiscount(new Money(100m)).Should().Be(new Money(100m));
    }

    [Fact]
    public void CalculateDiscount_PercentageHundred_ReturnsSubtotal()
    {
        var c = PercentageCoupon(percent: 100m);
        c.CalculateDiscount(new Money(80m)).Should().Be(new Money(80m));
    }

    [Fact]
    public void CalculateDiscount_PercentageRounds_HalfUp()
    {
        var c = PercentageCoupon(percent: 33m);
        // 99.99 * 33/100 = 32.9967 → arredonda para 33.00
        c.CalculateDiscount(new Money(99.99m)).Should().Be(new Money(33.00m));
    }

    [Fact]
    public void Use_IncrementsCounter()
    {
        var c = PercentageCoupon();
        c.Use(new Money(100m));
        c.CurrentUses.Should().Be(1);
    }
}
