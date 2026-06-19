using NSubstitute;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Finance;
using Store.Domain.Finance;
using Store.Domain.Payments;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Finance;

/// <summary>Motor de reconciliação financeira (ADR-042): classificação e totais.</summary>
public sealed class FinancialReconciliationServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    private readonly DateTime _start = ApplicationTestHost.FixedUtcNow.AddDays(-1);
    private readonly DateTime _end = ApplicationTestHost.FixedUtcNow;
    private FinancialReconciliationRun? _captured;

    public FinancialReconciliationServiceTests()
    {
        _host.FinancialReconciliation
            .When(r => r.AddRun(Arg.Any<FinancialReconciliationRun>()))
            .Do(ci => _captured = ci.Arg<FinancialReconciliationRun>());
    }

    public void Dispose() => _host.Dispose();

    private IFinancialReconciliationService Sut => _host.Resolve<IFinancialReconciliationService>();

    private void Internal(params InternalPaymentReconciliationRecord[] rows) =>
        _host.FinancialReconciliation
            .GetInternalPaymentsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(rows);

    private void External(params ExternalPaymentReconciliationRecord[] rows) =>
        _host.ReconciliationProvider
            .GetPaymentsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(rows);

    private static InternalPaymentReconciliationRecord Pay(
        string orderNumber, decimal amount, PaymentStatus status = PaymentStatus.Approved,
        Guid? orderId = null, DateTime? createdAt = null) =>
        new(Guid.NewGuid(), orderId ?? Guid.NewGuid(), orderNumber, null, amount, "BRL", status,
            "credit_card", createdAt ?? new DateTime(2026, 5, 11, 0, 0, 0, DateTimeKind.Utc), null);

    private static ExternalPaymentReconciliationRecord Ext(
        string orderRef, decimal gross, ExternalPaymentStatus status = ExternalPaymentStatus.Approved,
        decimal fee = 4.99m, decimal refunded = 0, decimal chargeback = 0) =>
        new("Fake", $"EXT-{Guid.NewGuid():N}", orderRef, gross, gross - fee, fee, refunded, chargeback,
            status, "credit_card", null, null);

    private async Task<FinancialReconciliationRun> RunAsync()
    {
        await Sut.RunAsync("Fake", _start, _end, FinancialReconciliationTrigger.Manual, Guid.NewGuid(), default);
        _captured.Should().NotBeNull();
        return _captured!;
    }

    [Fact]
    public async Task Matched_WithExpectedFee_NoDivergence()
    {
        Internal(Pay("ORD-1", 100m));
        External(Ext("ORD-1", 100m, fee: 4.99m));

        var run = await RunAsync();

        run.Status.Should().Be(FinancialReconciliationStatus.Completed);
        run.TotalDivergent.Should().Be(0);
        run.TotalMatched.Should().Be(1);
        run.GrossDifferenceAmount.Amount.Should().Be(0m);
        run.NetDifferenceAmount.Amount.Should().Be(0m); // taxa é esperada, não é divergência
        run.Items.Should().BeEmpty();
        run.TotalProviderFeesAmount.Amount.Should().Be(4.99m);
    }

    [Fact]
    public async Task AmountMismatch_IsDetected()
    {
        Internal(Pay("ORD-1", 100m));
        External(Ext("ORD-1", 90m));

        var run = await RunAsync();

        run.Status.Should().Be(FinancialReconciliationStatus.CompletedWithDivergences);
        run.Items.Should().ContainSingle(i => i.DivergenceType == FinancialDivergenceType.AmountMismatch);
        run.GrossDifferenceAmount.Amount.Should().Be(10m);
    }

    [Fact]
    public async Task ApprovedInternal_MissingInProvider()
    {
        Internal(Pay("ORD-1", 100m));
        External(); // vazio

        var run = await RunAsync();

        run.TotalMissingInProvider.Should().Be(1);
        run.Items.Should().ContainSingle(i => i.DivergenceType == FinancialDivergenceType.MissingInProvider);
    }

    [Fact]
    public async Task ProviderRecord_MissingInternally_IsCritical()
    {
        Internal(); // nenhum pagamento interno
        External(Ext("GHOST", 100m));

        var run = await RunAsync();

        run.TotalMissingInternally.Should().Be(1);
        run.Items.Should().ContainSingle(i =>
            i.DivergenceType == FinancialDivergenceType.MissingInternally
            && i.Severity == FinancialDivergenceSeverity.Critical);
    }

    [Fact]
    public async Task PendingInternal_ApprovedExternal_StatusMismatchCritical()
    {
        Internal(Pay("ORD-1", 100m, PaymentStatus.Pending));
        External(Ext("ORD-1", 100m, ExternalPaymentStatus.Approved));

        var run = await RunAsync();

        run.Items.Should().ContainSingle(i =>
            i.DivergenceType == FinancialDivergenceType.StatusMismatch
            && i.Severity == FinancialDivergenceSeverity.Critical);
    }

    [Fact]
    public async Task RefundedInternal_NotRefundedProvider_RefundMismatch()
    {
        Internal(Pay("ORD-1", 100m, PaymentStatus.Refunded));
        External(Ext("ORD-1", 100m, ExternalPaymentStatus.Approved));

        var run = await RunAsync();

        run.Items.Should().ContainSingle(i => i.DivergenceType == FinancialDivergenceType.RefundMismatch);
    }

    [Fact]
    public async Task Chargeback_IsDetected_AndRaisesAlert()
    {
        Internal(Pay("ORD-1", 100m));
        External(Ext("ORD-1", 100m, ExternalPaymentStatus.Chargeback, chargeback: 100m));

        var run = await RunAsync();

        run.Items.Should().ContainSingle(i =>
            i.DivergenceType == FinancialDivergenceType.ChargebackDetected
            && i.Severity == FinancialDivergenceSeverity.Critical);
        run.TotalChargebackAmount.Amount.Should().Be(100m);
        // Divergência crítica gera OperationalAlert.
        _host.OperationalAlerts.Received().Add(Arg.Any<Store.Domain.Operations.OperationalAlert>());
    }

    [Fact]
    public async Task DuplicatePayment_SameOrder_IsCritical()
    {
        var orderId = Guid.NewGuid();
        Internal(
            Pay("ORD-1", 100m, orderId: orderId),
            Pay("ORD-1", 100m, orderId: orderId));
        External(Ext("ORD-1", 100m));

        var run = await RunAsync();

        run.Items.Should().Contain(i =>
            i.DivergenceType == FinancialDivergenceType.DuplicatePayment
            && i.Severity == FinancialDivergenceSeverity.Critical);
    }

    [Fact]
    public async Task RecentPendingInternal_NoExternal_IsNotDivergence()
    {
        // Pendente recente (criado "agora") sem provider não é divergência.
        Internal(Pay("ORD-1", 100m, PaymentStatus.Pending, createdAt: ApplicationTestHost.FixedUtcNow));
        External();

        var run = await RunAsync();

        run.TotalDivergent.Should().Be(0);
        run.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Totals_AreComputedCorrectly()
    {
        Internal(Pay("ORD-1", 200m), Pay("ORD-2", 100m));
        External(Ext("ORD-1", 200m, fee: 10m), Ext("ORD-2", 100m, fee: 5m));

        var run = await RunAsync();

        run.TotalInternalGrossAmount.Amount.Should().Be(300m);
        run.TotalProviderGrossAmount.Amount.Should().Be(300m);
        run.TotalProviderFeesAmount.Amount.Should().Be(15m);
        run.TotalProviderNetAmount.Amount.Should().Be(285m);
        run.NetDifferenceAmount.Amount.Should().Be(0m);
        run.TotalPayments.Should().Be(2);
        run.TotalMatched.Should().Be(2);
    }

    [Fact]
    public async Task UnknownProvider_FailsRunGracefully()
    {
        await Sut.RunAsync("Nonexistent", _start, _end, FinancialReconciliationTrigger.Manual, Guid.NewGuid(), default);
        _captured!.Status.Should().Be(FinancialReconciliationStatus.Failed);
    }
}
