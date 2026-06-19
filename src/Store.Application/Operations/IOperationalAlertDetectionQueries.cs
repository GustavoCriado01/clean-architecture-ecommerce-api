using Store.Domain.Operations;

namespace Store.Application.Operations;

/// <summary>
/// Consultas de detecção da Central de Alertas (ADR-041). Retornam apenas
/// "candidatos" leves (sem carregar agregados inteiros) para o serviço de detecção
/// transformar em alertas. Implementadas na Infraestrutura sobre o DbContext.
/// </summary>
public interface IOperationalAlertDetectionQueries
{
    Task<IReadOnlyList<StuckOrderCandidate>> GetStuckOrdersAsync(
        DateTime awaitingPaymentBefore,
        DateTime processingBefore,
        DateTime manualReviewBefore,
        int batchSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaidWithoutShipmentCandidate>> GetPaidWithoutShipmentAsync(
        DateTime paidBefore, int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<StuckPaymentCandidate>> GetReconciliationStuckAsync(
        DateTime before, int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<StuckPaymentCandidate>> GetRefundPendingStuckAsync(
        DateTime before, int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<FailedShipmentCandidate>> GetFailedShipmentsAsync(
        int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<LowStockCandidate>> GetLowStockAsync(
        int threshold, int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<OpenIssueCandidate>> GetOpenIssuesAsync(
        int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmailFailureCandidate>> GetEmailFailuresAsync(
        int minFailures, DateTime since, int batchSize, CancellationToken cancellationToken);
}

public sealed record StuckOrderCandidate(Guid OrderId, string OrderNumber, string Status, int MinutesStuck);
public sealed record PaidWithoutShipmentCandidate(Guid OrderId, string OrderNumber, int MinutesSincePaid);
public sealed record StuckPaymentCandidate(Guid PaymentId, Guid OrderId, int MinutesStuck);
public sealed record FailedShipmentCandidate(Guid ShipmentId, Guid OrderId, int RetryCount, bool RetryExhausted);
public sealed record LowStockCandidate(Guid ProductId, string ProductName, int Stock);
public sealed record OpenIssueCandidate(
    Guid IssueId, Guid OrderId, OperationalIssueType Type, OperationalIssueSeverity Severity, string Description, Guid? PaymentId, Guid? ShipmentId);
public sealed record EmailFailureCandidate(string TemplateKey, string? EntityId, int FailureCount, string? LastError);
