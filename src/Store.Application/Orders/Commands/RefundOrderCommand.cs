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

/// <summary>
/// BUGFIX SPRINT — reembolsar um pedido agora resulta em:
///   Order.Status  = Cancelled  (status comercial)
///   Payment.Status = Refunded  (status financeiro)
///
/// Refunded é EXCLUSIVO de Payment. O pedido nunca termina em Refunded.
///
/// Sequência (atômica, em uma única UnitOfWork):
///   1. Valida pré-condições (estados dos agregados, mensagens amigáveis).
///   2. Restock opcional dos itens.
///   3. <c>order.Cancel(reason)</c> + <c>payment.Refund()</c> via
///      <see cref="IOrderCancellationService"/> — fonte única da regra.
/// </summary>
public sealed record RefundOrderCommand(
    Guid OrderId,
    bool RestockItems,
    string? Reason,
    string? ConfirmationText = null) : ICommand;

internal sealed class RefundOrderCommandValidator : AbstractValidator<RefundOrderCommand>
{
    public RefundOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        // Estorno é ação financeira crítica e sempre administrativa: motivo obrigatório (ADR-044).
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Informe o motivo do estorno.")
            .MaximumLength(500);
    }
}

internal sealed class RefundOrderCommandHandler : ICommandHandler<RefundOrderCommand>
{
    private readonly IOrderRepository _orders;
    private readonly IPaymentRepository _payments;
    private readonly IOrderCancellationService _cancellation;
    private readonly IAdminAuditLogger _audit;
    private readonly IValidator<RefundOrderCommand> _validator;

    public RefundOrderCommandHandler(
        IOrderRepository orders,
        IPaymentRepository payments,
        IOrderCancellationService cancellation,
        IAdminAuditLogger audit,
        IValidator<RefundOrderCommand> validator)
    {
        _orders = orders;
        _payments = payments;
        _cancellation = cancellation;
        _audit = audit;
        _validator = validator;
    }

    public async Task HandleAsync(RefundOrderCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // Pré-condições explícitas para mensagens claras. O domínio também
        // rejeitaria os estados inválidos, mas com mensagens genéricas.
        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        // CONFIRMAÇÃO REFORÇADA (ADR-044): o admin precisa digitar o número do pedido.
        // Backend é a fonte da verdade — não confia só no modal.
        var confirmation = command.ConfirmationText?.Trim();
        if (!string.Equals(confirmation, order.OrderNumber, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(
                $"Confirmação inválida. Digite o número do pedido ({order.OrderNumber}) para estornar.",
                BusinessRuleCodes.ConfirmationRequired);
        }

        if (order.Status is OrderStatus.Shipped
            or OrderStatus.Delivered
            or OrderStatus.Canceled
            or OrderStatus.Refunded) // legacy data — não acontece a partir desta sprint
        {
            throw new BusinessRuleException("Pedidos enviados não podem ser reembolsados.");
        }

        var payment = await _payments.GetByOrderIdAsync(order.Id, cancellationToken);
        if (payment is null)
            throw new BusinessRuleException("Apenas pagamentos aprovados podem ser reembolsados.");

        // Mensagens dedicadas para os estados de estorno (ADR-044): evita o genérico
        // "apenas aprovados" quando o problema real é estorno já feito/em andamento.
        if (payment.Status is PaymentStatus.Refunded)
            throw new BusinessRuleException(
                "Este pagamento já foi estornado.", BusinessRuleCodes.AlreadyRefunded);
        if (payment.Status is PaymentStatus.RefundPending)
            throw new BusinessRuleException(
                "Já existe um estorno pendente para este pagamento.", BusinessRuleCodes.RefundAlreadyPending);
        if (payment.Status != PaymentStatus.Approved)
            throw new BusinessRuleException("Apenas pagamentos aprovados podem ser reembolsados.");

        // Log ANTES da chamada (o serviço comita a transação que inclui este log).
        await _audit.LogAsync(
            AdminAuditAction.PaymentRefunded,
            AuditedEntityType.Payment,
            payment.Id.ToString(),
            order.OrderNumber,
            $"Pagamento do pedido #{order.OrderNumber} reembolsado.",
            metadata: new { command.RestockItems, command.Reason },
            cancellationToken: cancellationToken);

        // Fonte única da regra: cancela o pedido + reembolsa o pagamento na mesma
        // transação. A devolução física é automática (reservas consumidas, pré-envio);
        // isRefund=true marca os movimentos de estoque como Refund.
        await _cancellation.CancelWithAutoRefundAsync(
            command.OrderId,
            command.Reason,
            isRefund: true,
            cancellationToken);
    }
}
