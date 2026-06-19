using Store.Domain.Exceptions;
using Store.Domain.Finance;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain;

public class FinancialReconciliationTests
{
    private static readonly DateTime Now = new(2026, 6, 16, 12, 0, 0, DateTimeKind.Utc);

    private static FinancialReconciliationRun NewRun() => FinancialReconciliationRun.Start(
        "Fake", Now.AddDays(-1), Now, FinancialReconciliationTrigger.Manual, Now, Guid.NewGuid());

    private static FinancialReconciliationTotals ZeroTotals() => new(
        Money.Zero(), Money.Zero(), Money.Zero(), Money.Zero(),
        Money.Zero(), Money.Zero(), Money.Zero(), Money.Zero());

    [Fact]
    public void Start_RequiresValidPeriod()
    {
        var act = () => FinancialReconciliationRun.Start(
            "Fake", Now, Now, FinancialReconciliationTrigger.Manual, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Start_BeginsRunning()
    {
        var run = NewRun();
        run.Status.Should().Be(FinancialReconciliationStatus.Running);
        run.Items.Should().BeEmpty();
    }

    [Fact]
    public void Complete_WithoutDivergences_IsCompleted()
    {
        var run = NewRun();
        run.Complete(ZeroTotals(), new FinancialReconciliationCounters(1, 1, 1, 0, 0, 0), Now);
        run.Status.Should().Be(FinancialReconciliationStatus.Completed);
        run.FinishedAt.Should().Be(Now);
    }

    [Fact]
    public void Complete_WithDivergences_IsCompletedWithDivergences()
    {
        var run = NewRun();
        run.Complete(ZeroTotals(), new FinancialReconciliationCounters(2, 2, 1, 1, 1, 0), Now);
        run.Status.Should().Be(FinancialReconciliationStatus.CompletedWithDivergences);
    }

    [Fact]
    public void Fail_SetsFailed()
    {
        var run = NewRun();
        run.Fail("provider down", Now);
        run.Status.Should().Be(FinancialReconciliationStatus.Failed);
        run.FailureReason.Should().Be("provider down");
    }

    [Fact]
    public void AddItem_FromAnotherRun_Throws()
    {
        var run = NewRun();
        var alien = FinancialReconciliationItem.Create(
            Guid.NewGuid(), "Fake", FinancialDivergenceType.AmountMismatch,
            FinancialDivergenceSeverity.Warning, Money.Zero(), Now);
        var act = () => run.AddItem(alien);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Item_Review_StampsAdminAndIsTerminalGuarded()
    {
        var run = NewRun();
        var item = FinancialReconciliationItem.Create(
            run.Id, "Fake", FinancialDivergenceType.AmountMismatch,
            FinancialDivergenceSeverity.Warning, Money.Zero(), Now);
        var admin = Guid.NewGuid();

        item.MarkReviewed(admin, "ok", Now);
        item.Status.Should().Be(FinancialReconciliationItemStatus.Reviewed);
        item.ReviewedByAdminUserId.Should().Be(admin);

        item.Resolve(admin, "done", Now); // Reviewed não é terminal → permite resolver
        item.Status.Should().Be(FinancialReconciliationItemStatus.Resolved);

        var act = () => item.Ignore(admin, "x", Now); // Resolved é terminal
        act.Should().Throw<DomainException>();
    }
}
