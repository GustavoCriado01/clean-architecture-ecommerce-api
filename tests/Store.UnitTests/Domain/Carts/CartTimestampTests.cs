using Store.Domain.Carts;

namespace Store.UnitTests.Domain.Carts;

public class CartTimestampTests
{
    private static readonly DateTime Created = new(2026, 6, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_SetsCreatedAndUpdatedToNow()
    {
        var cart = new Cart(Guid.NewGuid(), Created);

        cart.CreatedAt.Should().Be(Created);
        cart.UpdatedAt.Should().Be(Created);
    }

    [Fact]
    public void Touch_AdvancesUpdatedAt_WithoutChangingCreatedAt()
    {
        var cart = new Cart(Guid.NewGuid(), Created);
        var later = Created.AddHours(2);

        cart.Touch(later);

        cart.UpdatedAt.Should().Be(later);
        cart.CreatedAt.Should().Be(Created);
    }
}
