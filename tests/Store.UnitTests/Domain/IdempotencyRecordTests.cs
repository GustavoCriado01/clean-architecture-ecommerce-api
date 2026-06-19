using Store.Domain.Exceptions;
using Store.Domain.Idempotency;

namespace Store.UnitTests.Domain;

public class IdempotencyRecordTests
{
    private static readonly DateTime Now = new(2026, 6, 16, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void New_StartsInProgress_AndNotExpired()
    {
        var rec = new IdempotencyRecord("Checkout", "k1", "hash", Now, TimeSpan.FromHours(48));

        rec.Status.Should().Be(IdempotencyStatus.InProgress);
        rec.IsExpired(Now).Should().BeFalse();
        rec.IsExpired(Now.AddHours(49)).Should().BeTrue();
    }

    [Fact]
    public void MarkCompleted_StoresReference()
    {
        var rec = new IdempotencyRecord("Checkout", "k1", null, Now, TimeSpan.FromHours(1));
        var orderId = Guid.NewGuid();

        rec.MarkCompleted("Order", orderId, Now);

        rec.Status.Should().Be(IdempotencyStatus.Completed);
        rec.ResponseReferenceType.Should().Be("Order");
        rec.ResponseReferenceId.Should().Be(orderId);
        rec.CompletedAt.Should().Be(Now);
    }

    [Fact]
    public void MarkFailed_AllowsRetry()
    {
        var rec = new IdempotencyRecord("PaymentCreate", "k1", null, Now, TimeSpan.FromHours(1));
        rec.MarkFailed(Now);
        rec.Status.Should().Be(IdempotencyStatus.Failed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void New_InvalidScopeOrKey_Throws(string bad)
    {
        var actScope = () => new IdempotencyRecord(bad, "k", null, Now, TimeSpan.FromHours(1));
        var actKey = () => new IdempotencyRecord("Checkout", bad, null, Now, TimeSpan.FromHours(1));
        actScope.Should().Throw<DomainException>();
        actKey.Should().Throw<DomainException>();
    }
}
