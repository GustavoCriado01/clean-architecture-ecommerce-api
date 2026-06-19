using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Application.Operations;
using Store.Application.Payments.Services;
using Store.Application.Shipping;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Orders.Services;

internal sealed class OrderCancellationService : IOrderCancellationService
{
    private readonly IOrderRepository _orders;
    private readonly IPaymentRepository _payments;
    private readonly IInventoryReservationService _reservations;
    private readonly IShipmentService _shipments;
    private readonly IPaymentRefundService _refundService;
    private readonly IOperationalIssueService _issueService;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<OrderCancellationService> _logger;

    public OrderCancellationService(
        IOrderRepository orders,
        IPaymentRepository payments,
        IInventoryReservationService reservations,
        IShipmentService shipments,
        IPaymentRefundService refundService,
        IOperationalIssueService issueService,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        ILogger<OrderCancellationService> logger)
    {
        _orders = orders;
        _payments = payments;
        _reservations = reservations;
        _shipments = shipments;
        _refundService = refundService;
        _issueService = issueService;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task CancelWithAutoRefundAsync(
        Guid orderId,
        string? reason,
        bool isRefund,
        CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(orderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), orderId);

        // RESERVA DE ESTOQUE (reservation-aware, automático):
        //  - reservas ATIVAS (pedido ainda não pago) → liberadas (devolve disponível);
        //  - reservas CONSUMED (pago, físico já caiu) → estoque físico devolvido,
        //    pois um pedido só é cancelável antes do envio (Shipped/Delivered não transitam).
        // `isRefund` define o tipo do movimento de devolução (Refund vs Cancellation).
        await _reservations.ReleaseReservationsAsync(orderId, order.OrderNumber, cancellationToken);
        await _reservations.RestockConsumedAsync(orderId, order.OrderNumber, isRefund, cancellationToken);

        // Transição do pedido — o domínio rejeita transições inválidas
        // (ex.: re-cancelar). Isso evita state corruption em chamadas duplicadas.
        order.Cancel(reason);
        _orders.Update(order);

        // FRETE (ADR-035): se existir frete criado, solicita o cancelamento ao
        // provider. Falha gera issue ShipmentCancelFailed (revisão manual) sem
        // bloquear o cancelamento do pedido. Não salva aqui (mesma transação).
        await _shipments.RequestCancelForOrderAsync(orderId, cancellationToken);

        // PAGAMENTO (ADR-034): estorno resiliente via gateway. Só Approved/LateApproved
        // geram estorno — Refunded/Refused/Canceled/Pending ficam intocados (idempotente).
        var payment = await _payments.GetByOrderIdAsync(orderId, cancellationToken);
        var refundOutcome = "n/a";
        if (payment is not null && payment.Status is PaymentStatus.Approved or PaymentStatus.LateApproved)
        {
            var refunded = await _refundService.TryRefundAsync(payment, orderId, cancellationToken);
            if (refunded)
            {
                refundOutcome = "refunded";
            }
            else
            {
                // Estorno falhou: pedido segue Cancelled, pagamento em RefundFailed,
                // issue aberta para a operação resolver manualmente (cenário #10).
                refundOutcome = "refund_failed";
                await _issueService.RaiseAsync(
                    orderId,
                    OperationalIssueType.RefundFailed,
                    OperationalIssueSeverity.High,
                    $"Falha ao estornar o pagamento do pedido #{order.OrderNumber}: {payment.RefundFailureReason}",
                    cancellationToken,
                    paymentId: payment.Id);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order {OrderId} cancelled (isRefund={IsRefund}). Refund outcome: {Outcome}.",
            order.Id, isRefund, refundOutcome);
    }
}
