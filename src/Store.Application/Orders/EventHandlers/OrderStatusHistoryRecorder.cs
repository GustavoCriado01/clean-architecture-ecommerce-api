using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Common;
using Store.Domain.Invoices;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Orders.EventHandlers;

/// <summary>Marcador de reason para o evento "nota fiscal cancelada" na timeline.</summary>
public static class OrderHistoryMarkers
{
    public const string InvoiceCancelled = "invoice_cancelled";
}

/// <summary>
/// Registra uma entrada em <c>order_status_history</c> a cada transição
/// relevante do pedido. Mapeia o tipo do evento para o <c>NewStatus</c>.
/// O <c>PreviousStatus</c> é lido do último registro histórico do pedido —
/// na primeira transição, é null.
/// </summary>
internal sealed class OrderStatusHistoryRecorder :
    IDomainEventHandler<OrderCreatedDomainEvent>,
    IDomainEventHandler<OrderPaidDomainEvent>,
    IDomainEventHandler<OrderPreparingDomainEvent>,
    IDomainEventHandler<OrderShippedDomainEvent>,
    IDomainEventHandler<OrderDeliveredDomainEvent>,
    IDomainEventHandler<OrderCanceledDomainEvent>,
    IDomainEventHandler<OrderInvoicePendingDomainEvent>,
    IDomainEventHandler<OrderInvoiceIssuedDomainEvent>,
    IDomainEventHandler<OrderInvoiceCancelledDomainEvent>
{
    private readonly IOrderStatusHistoryRepository _history;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;

    public OrderStatusHistoryRecorder(
        IOrderStatusHistoryRepository history,
        ICurrentUserService currentUser,
        IDateTimeProvider clock)
    {
        _history = history;
        _currentUser = currentUser;
        _clock = clock;
    }

    public Task HandleAsync(OrderCreatedDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Created, reason: null, ct);

    public Task HandleAsync(OrderPaidDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Paid, reason: null, ct);

    public Task HandleAsync(OrderPreparingDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Preparing, reason: null, ct);

    public Task HandleAsync(OrderShippedDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Shipped, reason: e.TrackingCode, ct);

    public Task HandleAsync(OrderDeliveredDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Delivered, reason: null, ct);

    public Task HandleAsync(OrderCanceledDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.Canceled, e.Reason, ct);

    public Task HandleAsync(OrderInvoicePendingDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.AwaitingInvoice, reason: null, ct);

    public Task HandleAsync(OrderInvoiceIssuedDomainEvent e, CancellationToken ct) =>
        RecordAsync(e.OrderId, OrderStatus.InvoiceIssued, reason: null, ct);

    // Cancelamento da nota não muda o status do pedido: registramos um marcador
    // (NewStatus = status atual) para a timeline reconhecer "nota fiscal cancelada".
    public async Task HandleAsync(OrderInvoiceCancelledDomainEvent e, CancellationToken ct)
    {
        var prior = await _history.ListByOrderIdAsync(e.OrderId, ct);
        var current = prior.Count > 0 ? prior[^1].NewStatus : OrderStatus.Created;

        _history.Add(new OrderStatusHistoryEntry(
            orderId: e.OrderId,
            previousStatus: current,
            newStatus: current,
            changedByUserId: _currentUser.UserId,
            changedByRole: _currentUser.UserRole,
            reason: OrderHistoryMarkers.InvoiceCancelled,
            createdAt: _clock.UtcNow));
    }

    private async Task RecordAsync(
        Guid orderId,
        OrderStatus newStatus,
        string? reason,
        CancellationToken cancellationToken)
    {
        var prior = await _history.ListByOrderIdAsync(orderId, cancellationToken);
        var previous = prior.Count > 0 ? prior[^1].NewStatus : (OrderStatus?)null;

        var entry = new OrderStatusHistoryEntry(
            orderId: orderId,
            previousStatus: previous,
            newStatus: newStatus,
            changedByUserId: _currentUser.UserId,
            changedByRole: _currentUser.UserRole,
            reason: reason,
            createdAt: _clock.UtcNow);

        _history.Add(entry);
    }
}
