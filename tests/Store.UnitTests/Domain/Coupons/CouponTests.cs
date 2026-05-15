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

    [Fact]
    public void Use_IncrementsCounter()
    {
        var c = PercentageCoupon();
        c.Use(new Money(100m));
        c.CurrentUses.Should().Be(1);
    }
}
