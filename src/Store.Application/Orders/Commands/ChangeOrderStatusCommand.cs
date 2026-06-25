using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Orders.Services;
using Store.Domain.Auditing;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Orders.Commands;

public sealed record ChangeOrderStatusCommand(Guid OrderId, OrderStatus NewStatus) : ICommand;

internal sealed class ChangeOrderStatusCommandValidator : AbstractValidator<ChangeOrderStatusCommand>
{
    public ChangeOrderStatusCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.NewStatus).IsInEnum();
    }
}

internal sealed class ChangeOrderStatusCommandHandler : ICommandHandler<ChangeOrderStatusCommand>
{
    private readonly IOrderRepository _orders;
    private readonly IPaymentRepository _payments;
    private readonly IOrderInvoiceRepository _invoices;
    private readonly IOrderCancellationService _cancellationService;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ChangeOrderStatusCommand> _validator;

    public ChangeOrderStatusCommandHandler(
        IOrderRepository orders,
        IPaymentRepository payments,
        IOrderInvoiceRepository invoices,
        IOrderCancellationService cancellationService,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<ChangeOrderStatusCommand> validator)
    {
        _orders = orders;
        _payments = payments;
        _invoices = invoices;
        _cancellationService = cancellationService;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // BUGFIX SPRINT — admin cancel via change-status agora também aciona o
        // refund automático. Delega para o serviço compartilhado (mesma regra
        // do CancelOrderCommand) para evitar duplicação.
        if (command.NewStatus == OrderStatus.Canceled)
        {
            var orderToCancel = await _orders.GetByIdAsync(command.OrderId, cancellationToken);
            if (orderToCancel is not null)
            {
                await _audit.LogAsync(
                    AdminAuditAction.OrderCancelled,
                    AuditedEntityType.Order,
                    orderToCancel.Id.ToString(),
                    orderToCancel.OrderNumber,
                    $"Pedido #{orderToCancel.OrderNumber} cancelado.",
                    cancellationToken: cancellationToken);
            }

            await _cancellationService.CancelWithAutoRefundAsync(
                command.OrderId,
                reason: null,
                isRefund: false,
                cancellationToken);
            return;
        }

        // BUGFIX SPRINT — Order.Status = Refunded foi proibido. O admin não
        // pode mais "alterar status para Refunded" — para estornar, use
        // o endpoint POST /api/orders/{id}/refund (que cancela e reembolsa).
        if (command.NewStatus == OrderStatus.Refunded)
            throw new ValidationException(
                "Refunded é um status financeiro do pagamento. Use 'Reembolsar pagamento' — o pedido será automaticamente cancelado.");

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        var statusBefore = order.Status;

        // Cross-aggregate invariant: Paid/Preparing/Shipped require an Approved
        // payment. The domain alone can't express this (two aggregates), so we
        // enforce here. Manual QA found admin could flip an order to Paid while
        // the payment was still Pending — Phase 14 fix.
        if (command.NewStatus is OrderStatus.Paid or OrderStatus.Preparing or OrderStatus.Shipped
            or OrderStatus.AwaitingInvoice or OrderStatus.InvoiceIssued)
        {
            var payment = await _payments.GetByOrderIdAsync(command.OrderId, cancellationToken);
            if (payment is null || payment.Status != PaymentStatus.Approved)
                throw new BusinessRuleException("Aprove o pagamento antes de alterar o status do pedido.");
        }

        // Cross-aggregate: "Nota Fiscal Emitida" só é válido quando existe, de
        // fato, uma nota fiscal válida (ativa e não cancelada) associada ao
        // pedido. Sem isto o admin marcava o pedido como emitido sem nota — QA.
        if (command.NewStatus == OrderStatus.InvoiceIssued
            && !await _invoices.HasValidInvoiceAsync(command.OrderId, cancellationToken))
        {
            throw new BusinessRuleException(
                "Não é possível marcar o pedido como Nota Fiscal Emitida sem uma nota fiscal válida associada.",
                "invoice_required_for_issuance");
        }

        switch (command.NewStatus)
        {
            case OrderStatus.AwaitingPayment: order.MarkAsAwaitingPayment(); break;
            case OrderStatus.Paid: order.MarkAsPaid(); break;
            case OrderStatus.Preparing: order.StartPreparing(); break;
            case OrderStatus.AwaitingInvoice: order.MarkAsAwaitingInvoice(); break;
            case OrderStatus.InvoiceIssued: order.MarkInvoiceIssued(); break;
            case OrderStatus.Shipped: order.Ship(); break;
            case OrderStatus.Delivered: order.MarkAsDelivered(); break;
            default:
                throw new ValidationException($"Status '{command.NewStatus}' não pode ser definido por ChangeOrderStatus.");
        }

        _orders.Update(order);

        await _audit.LogAsync(
            AdminAuditAction.OrderStatusChanged,
            AuditedEntityType.Order,
            order.Id.ToString(),
            order.OrderNumber,
            $"Status do pedido #{order.OrderNumber} alterado de {statusBefore} para {command.NewStatus}.",
            before: new { Status = statusBefore },
            after: new { Status = command.NewStatus },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
