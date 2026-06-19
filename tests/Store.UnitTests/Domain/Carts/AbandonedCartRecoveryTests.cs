using Store.Domain.Carts;
using Store.Domain.Exceptions;

namespace Store.UnitTests.Domain.Carts;

public class AbandonedCartRecoveryTests
{
    private static readonly DateTime Now = new(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    [Fact]
    public void Create_StartsPending_WithHashedToken_AndExpiry()
    {
        var (recovery, token) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "ana@example.com", Now, Week);

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Pending);
        token.Should().NotBeNullOrWhiteSpace();
        recovery.TokenHash.Should().Be(AbandonedCartRecovery.HashToken(token));
        // Token nunca é persistido em claro.
        recovery.TokenHash.Should().NotBe(token);
        recovery.ExpiresAt.Should().Be(Now.Add(Week));
        recovery.AttemptCount.Should().Be(0);
    }

    [Fact]
    public void Create_GeneratesUniqueTokens()
    {
        var (_, t1) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        var (_, t2) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        t1.Should().NotBe(t2);
    }

    [Fact]
    public void HashToken_IsDeterministic_AndDiffersPerInput()
    {
        AbandonedCartRecovery.HashToken("abc").Should().Be(AbandonedCartRecovery.HashToken("abc"));
        AbandonedCartRecovery.HashToken("abc").Should().NotBe(AbandonedCartRecovery.HashToken("abd"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_BlankEmail_Throws(string email)
    {
        var act = () => AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), email, Now, Week);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkSent_FromPending_TransitionsAndCountsAttempt()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);

        recovery.MarkSent(Now);

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Sent);
        recovery.SentAt.Should().Be(Now);
        recovery.AttemptCount.Should().Be(1);
    }

    [Fact]
    public void MarkSent_Twice_Throws()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        recovery.MarkSent(Now);

        var act = () => recovery.MarkSent(Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MarkClicked_IsIdempotent_AndPreservesFirstClick()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        recovery.MarkSent(Now);

        recovery.MarkClicked(Now);
        var firstClick = recovery.ClickedAt;
        recovery.MarkClicked(Now.AddMinutes(5));

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Clicked);
        recovery.ClickedAt.Should().Be(firstClick);
    }

    [Fact]
    public void MarkRecovered_SetsOrderAndIsIdempotent()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        recovery.MarkSent(Now);
        recovery.MarkClicked(Now);
        var orderId = Guid.NewGuid();

        recovery.MarkRecovered(orderId, Now.AddMinutes(10));
        recovery.MarkRecovered(Guid.NewGuid(), Now.AddMinutes(20)); // ignorado

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Recovered);
        recovery.RecoveredOrderId.Should().Be(orderId);
    }

    [Fact]
    public void MarkClicked_AfterRecovered_DoesNotRegress()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);
        recovery.MarkSent(Now);
        recovery.MarkRecovered(Guid.NewGuid(), Now);

        recovery.MarkClicked(Now.AddMinutes(1));

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Recovered);
    }

    [Fact]
    public void MarkFailed_SetsFailureReason()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);

        recovery.MarkFailed("smtp down", Now);

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Failed);
        recovery.FailureReason.Should().Be("smtp down");
    }

    [Fact]
    public void IsExpired_RespectsExpiry()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, Week);

        recovery.IsExpired(Now.Add(Week).AddSeconds(-1)).Should().BeFalse();
        recovery.IsExpired(Now.Add(Week).AddSeconds(1)).Should().BeTrue();
    }
}
