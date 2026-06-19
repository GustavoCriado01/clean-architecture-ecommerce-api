using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain;

/// <summary>
/// Cobertura de domínio do delete lógico (ADR-038): SoftDelete/Restore, guardas e
/// distinção em relação a IsActive nas 4 entidades.
/// </summary>
public class SoftDeleteTests
{
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 6, 16, 12, 0, 0, DateTimeKind.Utc);

    // ---- Produto -----------------------------------------------------------

    [Fact]
    public void Product_SoftDelete_SetsMetadata_AndKeepsIsActiveIndependent()
    {
        var product = SampleProduct();
        product.IsActive.Should().BeTrue();

        product.SoftDelete(Admin, "fora de linha", Now);

        product.IsDeleted.Should().BeTrue();
        product.DeletedAt.Should().Be(Now);
        product.DeletedByAdminUserId.Should().Be(Admin);
        product.DeleteReason.Should().Be("fora de linha");
        // Delete lógico não mexe em IsActive.
        product.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Product_SoftDelete_NullReason_IsStoredAsNull()
    {
        var product = SampleProduct();
        product.SoftDelete(Admin, "   ", Now);
        product.DeleteReason.Should().BeNull();
    }

    [Fact]
    public void Product_SoftDelete_Twice_Throws()
    {
        var product = SampleProduct();
        product.SoftDelete(Admin, null, Now);
        var act = () => product.SoftDelete(Admin, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Product_Deleted_CannotBeSold()
    {
        var product = SampleProduct(stock: 10);
        product.SoftDelete(Admin, null, Now);
        var act = () => product.EnsureCanBeSold(1);
        act.Should().Throw<DomainException>().WithMessage("*não está mais disponível*");
    }

    [Fact]
    public void Product_Deleted_CannotBeActivated()
    {
        var product = SampleProduct();
        product.SoftDelete(Admin, null, Now);
        var act = () => product.Activate();
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Product_Restore_ClearsMetadata()
    {
        var product = SampleProduct();
        product.SoftDelete(Admin, "x", Now);

        product.Restore(Admin, Now);

        product.IsDeleted.Should().BeFalse();
        product.DeletedAt.Should().BeNull();
        product.DeletedByAdminUserId.Should().BeNull();
        product.DeleteReason.Should().BeNull();
    }

    [Fact]
    public void Product_Restore_WhenNotDeleted_Throws()
    {
        var product = SampleProduct();
        var act = () => product.Restore(Admin, Now);
        act.Should().Throw<DomainException>();
    }

    // ---- Categoria ---------------------------------------------------------

    [Fact]
    public void Category_SoftDelete_And_Restore()
    {
        var category = SampleCategory();
        category.SoftDelete(Admin, "antiga", Now);
        category.IsDeleted.Should().BeTrue();

        category.Restore(Admin, Now);
        category.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void Category_Deleted_CannotBeActivated()
    {
        var category = SampleCategory();
        category.SoftDelete(Admin, null, Now);
        var act = () => category.Activate();
        act.Should().Throw<DomainException>();
    }

    // ---- Cliente -----------------------------------------------------------

    [Fact]
    public void Customer_SoftDelete_SetsMetadata()
    {
        var customer = SampleCustomer();
        customer.SoftDelete(Admin, "solicitação", Now);

        customer.IsDeleted.Should().BeTrue();
        customer.DeletedAt.Should().Be(Now);
        customer.DeletedByAdminUserId.Should().Be(Admin);
        customer.DeleteReason.Should().Be("solicitação");
    }

    [Fact]
    public void Customer_SoftDelete_Twice_Throws()
    {
        var customer = SampleCustomer();
        customer.SoftDelete(Admin, null, Now);
        var act = () => customer.SoftDelete(Admin, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Customer_Restore_ClearsMetadata()
    {
        var customer = SampleCustomer();
        customer.SoftDelete(Admin, null, Now);
        customer.Restore(Admin, Now);
        customer.IsDeleted.Should().BeFalse();
        customer.DeletedAt.Should().BeNull();
    }

    // ---- Cupom -------------------------------------------------------------

    [Fact]
    public void Coupon_Deleted_CannotBeUsed()
    {
        var coupon = PercentageCoupon();
        coupon.SoftDelete(Admin, null, Now);

        coupon.CanBeUsed(new Money(100m)).Should().BeFalse();
        var act = () => coupon.EnsureCanBeUsed(new Money(100m));
        act.Should().Throw<InvalidCouponException>().WithMessage("*não está mais disponível*");
    }

    [Fact]
    public void Coupon_Deleted_CannotBeActivated()
    {
        var coupon = PercentageCoupon();
        coupon.SoftDelete(Admin, null, Now);
        var act = () => coupon.Activate();
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Coupon_SoftDelete_And_Restore()
    {
        var coupon = FixedCoupon();
        coupon.SoftDelete(Admin, "encerrado", Now);
        coupon.IsDeleted.Should().BeTrue();

        coupon.Restore(Admin, Now);
        coupon.IsDeleted.Should().BeFalse();
        coupon.CanBeUsed(new Money(100m)).Should().BeTrue();
    }
}
