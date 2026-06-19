using NSubstitute;
using Store.Application.Operations;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Operations;

/// <summary>Job diário de consistência (ADR-043): classificação, escalonamento e idempotência.</summary>
public sealed class ConsistencyCheckServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private IConsistencyCheckService Sut => _host.Resolve<IConsistencyCheckService>();

    private static OrderOperationalIssue OpenIssue(Guid orderId, OperationalIssueType type) =>
        OrderOperationalIssue.Open(orderId, type, OperationalIssueSeverity.High, "x", ApplicationTestHost.FixedUtcNow);

    [Fact]
    public async Task TerminalOrderWithApprovedPayment_CreatesIssue_ManualReview()
    {
        var orderId = Guid.NewGuid();
        _host.ConsistencyQueries.GetTerminalOrdersWithApprovedPaymentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new TerminalOrderPaymentCandidate(orderId, "1001", OrderStatus.Canceled, Guid.NewGuid(), PaymentStatus.Approved) });

        var summary = await Sut.RunAsync(CancellationToken.None);

        summary.ManualReviewRequired.Should().BeGreaterThanOrEqualTo(1);
        _host.OperationalIssues.Received().Add(Arg.Is<OrderOperationalIssue>(
            i => i.IssueType == OperationalIssueType.PaymentApprovedAfterCancellation));
    }

    [Fact]
    public async Task DuplicatePayment_CreatesCriticalAlert_AndIssue()
    {
        var orderId = Guid.NewGuid();
        _host.ConsistencyQueries.GetDuplicateActivePaymentOrdersAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new DuplicatePaymentCandidate(orderId, "1002", 2) });

        await Sut.RunAsync(CancellationToken.None);

        _host.OperationalIssues.Received().Add(Arg.Is<OrderOperationalIssue>(
            i => i.IssueType == OperationalIssueType.FinancialReconciliationDivergence));
        _host.OperationalAlerts.Received().Add(Arg.Is<OperationalAlert>(
            a => a.Type == OperationalAlertType.FinancialReconciliationDivergence
                && a.Severity == OperationalAlertSeverity.Critical));
    }

    [Fact]
    public async Task ConsumedWithoutMovement_CreatesIssueAndAlert_NoRetroactiveFix()
    {
        var orderId = Guid.NewGuid();
        _host.ConsistencyQueries.GetConsumedReservationsWithoutMovementAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new MissingMovementCandidate(orderId, "1003", Guid.NewGuid(), "Camiseta") });

        await Sut.RunAsync(CancellationToken.None);

        _host.OperationalIssues.Received().Add(Arg.Any<OrderOperationalIssue>());
        _host.OperationalAlerts.Received().Add(Arg.Any<OperationalAlert>());
        // R12 nunca cria movimento retroativo: nenhum InventoryMovement é adicionado.
        _host.Movements.DidNotReceive().Add(Arg.Any<Store.Domain.Inventory.InventoryMovement>());
    }

    [Fact]
    public async Task ManualReviewStale_CreatesAlert()
    {
        var orderId = Guid.NewGuid();
        _host.ConsistencyQueries.GetManualReviewStaleOrdersAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new ManualReviewStaleCandidate(orderId, "1004", 8) });

        var summary = await Sut.RunAsync(CancellationToken.None);

        summary.AlertsCreated.Should().BeGreaterThanOrEqualTo(1);
        _host.OperationalAlerts.Received().Add(Arg.Is<OperationalAlert>(a => a.Type == OperationalAlertType.OrderStuck));
    }

    [Fact]
    public async Task OrphanReservation_IsAutoFixed()
    {
        _host.ConsistencyQueries.GetOrphanReservationOrdersAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new OrphanReservationCandidate(Guid.NewGuid(), "1005", OrderStatus.Expired) });

        var summary = await Sut.RunAsync(CancellationToken.None);

        summary.AutoFixed.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task OpenIssueWithoutAlert_CreatesAlert()
    {
        var issueId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        _host.AlertDetectionQueries.GetOpenIssuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new OpenIssueCandidate(issueId, orderId, OperationalIssueType.OrderStuck, OperationalIssueSeverity.Medium, "preso", null, null) });
        // Sem alerta ativo para a chave do espelho.
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((OperationalAlert?)null);

        await Sut.RunAsync(CancellationToken.None);

        _host.OperationalAlerts.Received().Add(Arg.Is<OperationalAlert>(a => a.Type == OperationalAlertType.OperationalIssueOpen));
    }

    [Fact]
    public async Task Idempotent_ExistingIssueAndAlert_NoDuplicate()
    {
        var orderId = Guid.NewGuid();
        _host.ConsistencyQueries.GetDuplicateActivePaymentOrdersAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new DuplicatePaymentCandidate(orderId, "1006", 2) });
        // Já existe issue aberta e alerta ativo → não recria.
        _host.OperationalIssues.GetOpenByOrderAndTypeAsync(orderId, OperationalIssueType.FinancialReconciliationDivergence, Arg.Any<CancellationToken>())
            .Returns(OpenIssue(orderId, OperationalIssueType.FinancialReconciliationDivergence));
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(
            OperationalAlertKeys.DuplicateApprovedPayment(orderId), Arg.Any<CancellationToken>())
            .Returns(OperationalAlert.Raise(OperationalAlertType.FinancialReconciliationDivergence,
                OperationalAlertSeverity.Critical, "k", "t", "d", "ConsistencyCheck", ApplicationTestHost.FixedUtcNow));

        var summary = await Sut.RunAsync(CancellationToken.None);

        _host.OperationalIssues.DidNotReceive().Add(Arg.Any<OrderOperationalIssue>());
        _host.OperationalAlerts.DidNotReceive().Add(Arg.Any<OperationalAlert>());
        summary.IssuesCreated.Should().Be(0);
        summary.AlertsCreated.Should().Be(0);
    }

    [Fact]
    public async Task ItemFailure_DoesNotStopOthers()
    {
        var bad = Guid.NewGuid();
        var good = Guid.NewGuid();
        _host.ConsistencyQueries.GetManualReviewStaleOrdersAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new ManualReviewStaleCandidate(bad, "BAD", 9),
                new ManualReviewStaleCandidate(good, "GOOD", 9),
            });
        // O primeiro item lança ao checar o alerta; o segundo deve seguir normalmente.
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(OperationalAlertKeys.ManualReviewStale(bad), Arg.Any<CancellationToken>())
            .Returns<OperationalAlert?>(_ => throw new InvalidOperationException("boom"));

        var summary = await Sut.RunAsync(CancellationToken.None);

        summary.Failed.Should().BeGreaterThanOrEqualTo(1);
        _host.OperationalAlerts.Received().Add(Arg.Is<OperationalAlert>(a => a.Title.Contains("GOOD")));
    }

    [Fact]
    public async Task Scanned_CountsCandidates()
    {
        _host.ConsistencyQueries.GetManualReviewStaleOrdersAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new ManualReviewStaleCandidate(Guid.NewGuid(), "A", 9),
                new ManualReviewStaleCandidate(Guid.NewGuid(), "B", 9),
            });

        var summary = await Sut.RunAsync(CancellationToken.None);

        summary.Scanned.Should().BeGreaterThanOrEqualTo(2);
    }
}
