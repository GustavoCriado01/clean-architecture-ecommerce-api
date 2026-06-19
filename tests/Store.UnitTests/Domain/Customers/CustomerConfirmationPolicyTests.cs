using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Customers;

public sealed class CustomerConfirmationPolicyTests
{
    private static readonly DateTime Now = new(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc);

    private static Customer NewCustomer(DateTime createdAt) =>
        new("Ana", new Email("ana@example.com"), "11999999999", now: createdAt);

    [Fact]
    public void RecentUnconfirmed_IsNotPurchaseBlocked()
    {
        var customer = NewCustomer(Now.AddDays(-5));
        customer.IsPurchaseBlocked(Now).Should().BeFalse();
    }

    [Fact]
    public void Unconfirmed_WithinGrace_IsNotBlocked()
    {
        var customer = NewCustomer(Now.AddDays(-29));
        customer.IsPurchaseBlocked(Now).Should().BeFalse();
    }

    [Fact]
    public void Unconfirmed_Over30Days_IsBlocked()
    {
        var customer = NewCustomer(Now.AddDays(-31));
        customer.IsPurchaseBlocked(Now).Should().BeTrue();
    }

    [Fact]
    public void Confirmed_OldAccount_IsNotBlocked()
    {
        var customer = NewCustomer(Now.AddDays(-200));
        customer.GenerateEmailConfirmationCode(Now.AddDays(-200));
        customer.ConfirmEmail(customer.EmailConfirmationCode!, Now.AddDays(-200));
        customer.IsPurchaseBlocked(Now).Should().BeFalse();
    }

    [Fact]
    public void Resend_FirstTime_IsAllowed()
    {
        var customer = NewCustomer(Now);
        customer.CanResendConfirmationCode(Now).Should().BeTrue();
    }

    [Fact]
    public void Resend_WithinCooldown_IsBlocked_ThenAllowedAfter()
    {
        var customer = NewCustomer(Now);
        customer.GenerateEmailConfirmationCode(Now);
        customer.EmailConfirmationSentAt.Should().Be(Now);

        customer.CanResendConfirmationCode(Now.AddSeconds(60)).Should().BeFalse();
        customer.CanResendConfirmationCode(Now.AddMinutes(2)).Should().BeTrue();
    }
}
