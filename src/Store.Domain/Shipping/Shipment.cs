using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Shipping;

/// <summary>
/// Frete de um pedido (ADR-035). Agregado próprio para que o fluxo logístico
/// evolua independentemente do status comercial do pedido: a criação do frete pode
/// FALHAR após o pagamento (o pedido permanece pago e vai para revisão/retry, NÃO é
/// cancelado) e o cancelamento do frete pode falhar (gera issue de revisão manual).
///
/// 1 frete por pedido nesta v1 (sem multi-CD / envios parciais).
/// </summary>
public sealed class Shipment : AggregateRoot
{
    private static readonly IReadOnlyDictionary<ShipmentStatus, ShipmentStatus[]> AllowedTransitions =
        new Dictionary<ShipmentStatus, ShipmentStatus[]>
        {
            [ShipmentStatus.NotRequested] = new[] { ShipmentStatus.PendingCreation },
            [ShipmentStatus.PendingCreation] = new[] { ShipmentStatus.Created, ShipmentStatus.CreationFailed },
            // Falha de criação: re-tenta, vai para revisão manual, ou é cancelado
            // junto com o pedido (sem frete criado no provider).
            [ShipmentStatus.CreationFailed] = new[]
            {
                ShipmentStatus.PendingCreation, ShipmentStatus.RequiresManualReview, ShipmentStatus.Cancelled,
            },
            [ShipmentStatus.Created] = new[]
            {
                ShipmentStatus.LabelGenerated, ShipmentStatus.Shipped, ShipmentStatus.CancelRequested,
            },
            [ShipmentStatus.LabelGenerated] = new[] { ShipmentStatus.Shipped, ShipmentStatus.CancelRequested },
            [ShipmentStatus.Shipped] = new[] { ShipmentStatus.Delivered },
            [ShipmentStatus.CancelRequested] = new[] { ShipmentStatus.Cancelled, ShipmentStatus.CancelFailed },
            // Falha de cancelamento: re-tenta ou vai para revisão manual.
            [ShipmentStatus.CancelFailed] = new[] { ShipmentStatus.CancelRequested, ShipmentStatus.RequiresManualReview },
            // Revisão manual: o admin decide o desfecho.
            [ShipmentStatus.RequiresManualReview] = new[]
            {
                ShipmentStatus.PendingCreation, ShipmentStatus.Created, ShipmentStatus.Cancelled,
            },
            [ShipmentStatus.Delivered] = Array.Empty<ShipmentStatus>(),
            [ShipmentStatus.Cancelled] = Array.Empty<ShipmentStatus>(),
        };

    public Guid OrderId { get; private set; }
    public ShipmentStatus Status { get; private set; }
    public string? ExternalShipmentId { get; private set; }
    public string? TrackingCode { get; private set; }
    public string? LastError { get; private set; }
    public int RetryCount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private Shipment() { }

    /// <summary>
    /// Cria o registro de frete já em <see cref="ShipmentStatus.PendingCreation"/>
    /// (criação solicitada ao provider). Acontece logo após o pagamento ser aprovado.
    /// </summary>
    public static Shipment RequestCreation(Guid orderId, DateTime now)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        return new Shipment
        {
            OrderId = orderId,
            Status = ShipmentStatus.PendingCreation,
            CreatedAt = now,
            UpdatedAt = now,
            RetryCount = 0,
        };
    }

    public void MarkCreated(string externalShipmentId, string? trackingCode, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(externalShipmentId))
            throw new DomainException("ExternalShipmentId é obrigatório.");
        TransitionTo(ShipmentStatus.Created);
        ExternalShipmentId = externalShipmentId.Trim();
        TrackingCode = string.IsNullOrWhiteSpace(trackingCode) ? TrackingCode : trackingCode.Trim();
        LastError = null;
        Touch(now);
    }

    public void MarkCreationFailed(string error, DateTime now)
    {
        TransitionTo(ShipmentStatus.CreationFailed);
        LastError = string.IsNullOrWhiteSpace(error) ? LastError : error.Trim();
        Touch(now);
    }

    public void RetryCreation(DateTime now)
    {
        TransitionTo(ShipmentStatus.PendingCreation);
        RetryCount++;
        Touch(now);
    }

    public void MarkShipped(DateTime now)
    {
        TransitionTo(ShipmentStatus.Shipped);
        Touch(now);
    }

    public void MarkDelivered(DateTime now)
    {
        TransitionTo(ShipmentStatus.Delivered);
        Touch(now);
    }

    public void RequestCancel(DateTime now)
    {
        TransitionTo(ShipmentStatus.CancelRequested);
        Touch(now);
    }

    public void MarkCancelled(DateTime now)
    {
        TransitionTo(ShipmentStatus.Cancelled);
        LastError = null;
        Touch(now);
    }

    public void MarkCancelFailed(string error, DateTime now)
    {
        TransitionTo(ShipmentStatus.CancelFailed);
        LastError = string.IsNullOrWhiteSpace(error) ? LastError : error.Trim();
        Touch(now);
    }

    public void FlagForManualReview(string? error, DateTime now)
    {
        TransitionTo(ShipmentStatus.RequiresManualReview);
        if (!string.IsNullOrWhiteSpace(error)) LastError = error.Trim();
        Touch(now);
    }

    public bool CanTransitionTo(ShipmentStatus next) => AllowedTransitions[Status].Contains(next);

    public bool IsTerminal() => Status is ShipmentStatus.Delivered or ShipmentStatus.Cancelled;

    private void TransitionTo(ShipmentStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new DomainException($"Transição inválida de frete: {Status} -> {next}.");
        Status = next;
    }

    private void Touch(DateTime now) => UpdatedAt = now;
}
