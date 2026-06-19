using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Operations;

/// <summary>
/// Consultas de detecção do job de consistência (ADR-043). Retornam "candidatos" leves
/// (sem carregar agregados inteiros), apenas para os casos NÃO cobertos pelos jobs
/// existentes / pela detecção da Central de Alertas. Implementadas na Infraestrutura.
/// </summary>
public interface IConsistencyCheckQueries
{
    /// <summary>Pedidos em estado terminal (Expired/Canceled) que ainda têm reserva ATIVA (órfã).</summary>
    Task<IReadOnlyList<OrphanReservationCandidate>> GetOrphanReservationOrdersAsync(
        int batchSize, CancellationToken cancellationToken);

    /// <summary>Pedidos Canceled/Expired com pagamento Approved/LateApproved (aprovação tardia).</summary>
    Task<IReadOnlyList<TerminalOrderPaymentCandidate>> GetTerminalOrdersWithApprovedPaymentAsync(
        int batchSize, CancellationToken cancellationToken);

    /// <summary>Pedidos com mais de um pagamento ATIVO (não Refused/Canceled) — duplicidade.</summary>
    Task<IReadOnlyList<DuplicatePaymentCandidate>> GetDuplicateActivePaymentOrdersAsync(
        int batchSize, CancellationToken cancellationToken);

    /// <summary>Pedidos parados em RequiresManualReview desde antes do corte.</summary>
    Task<IReadOnlyList<ManualReviewStaleCandidate>> GetManualReviewStaleOrdersAsync(
        DateTime createdBefore, int batchSize, CancellationToken cancellationToken);

    /// <summary>Reservas CONSUMIDAS sem o InventoryMovement de consumo correspondente (R12).</summary>
    Task<IReadOnlyList<MissingMovementCandidate>> GetConsumedReservationsWithoutMovementAsync(
        int batchSize, CancellationToken cancellationToken);
}

public sealed record OrphanReservationCandidate(Guid OrderId, string OrderNumber, OrderStatus OrderStatus);
public sealed record TerminalOrderPaymentCandidate(
    Guid OrderId, string OrderNumber, OrderStatus OrderStatus, Guid PaymentId, PaymentStatus PaymentStatus);
public sealed record DuplicatePaymentCandidate(Guid OrderId, string OrderNumber, int ActivePaymentCount);
public sealed record ManualReviewStaleCandidate(Guid OrderId, string OrderNumber, int HoursStuck);
public sealed record MissingMovementCandidate(Guid OrderId, string OrderNumber, Guid ProductId, string ProductName);
