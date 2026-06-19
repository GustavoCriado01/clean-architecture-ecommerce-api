using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Orders.Services;
using Store.Domain.Auditing;

namespace Store.Application.Orders.Commands;

/// <summary>
/// Cancela um pedido. <paramref name="IsAdministrative"/> distingue o cancelamento
/// feito por um admin (exige motivo + confirmação reforçada digitando o número do
/// pedido — ADR-044) do cancelamento que o próprio cliente faz no seu pedido (sem
/// essas exigências). A controller define a flag a partir do papel do usuário.
/// </summary>
public sealed record CancelOrderCommand(
    Guid OrderId,
    string? Reason = null,
    string? ConfirmationText = null,
    bool IsAdministrative = false) : ICommand;

internal sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
        // Motivo obrigatório APENAS no cancelamento administrativo (ADR-044).
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Informe o motivo do cancelamento.")
            .When(x => x.IsAdministrative);
    }
}

// BUGFIX SPRINT — delega para o serviço compartilhado IOrderCancellationService,
// que cancela o pedido E reembolsa o pagamento ativo (quando Approved) na mesma
// transação. Antes desta sprint, o handler só transicionava o pedido — a partir
// daqui o estado "Pedido Cancelado + Pagamento Pago" é inválido.
internal sealed class CancelOrderCommandHandler : ICommandHandler<CancelOrderCommand>
{
    private readonly IOrderCancellationService _cancellationService;
    private readonly IOrderRepository _orders;
    private readonly IAdminAuditLogger _audit;
    private readonly IValidator<CancelOrderCommand> _validator;

    public CancelOrderCommandHandler(
        IOrderCancellationService cancellationService,
        IOrderRepository orders,
        IAdminAuditLogger audit,
        IValidator<CancelOrderCommand> validator)
    {
        _cancellationService = cancellationService;
        _orders = orders;
        _audit = audit;
        _validator = validator;
    }

    public async Task HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // O serviço comita a transação; registramos o log ANTES para que ele
        // entre no mesmo SaveChanges. No-op quando o ator não é admin (cliente
        // cancelando o próprio pedido não gera trilha administrativa).
        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken);

        // CONFIRMAÇÃO REFORÇADA (ADR-044): no cancelamento administrativo o admin
        // precisa digitar o número do pedido. Reduz o risco de cancelar o pedido
        // errado. O backend é a fonte da verdade — não confia só no modal.
        if (command.IsAdministrative && order is not null)
        {
            var confirmation = command.ConfirmationText?.Trim();
            if (!string.Equals(confirmation, order.OrderNumber, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessRuleException(
                    $"Confirmação inválida. Digite o número do pedido ({order.OrderNumber}) para cancelar.",
                    BusinessRuleCodes.ConfirmationRequired);
            }
        }

        // JANELA DE CANCELAMENTO DO CLIENTE (ADR-048): o próprio cliente só pode
        // cancelar antes do envio. Depois de enviado, o fluxo é de suporte/devolução.
        // O admin NÃO sofre essa restrição (tem regras próprias e mais controladas).
        if (!command.IsAdministrative && order is not null && !order.CanBeCanceledByCustomer)
        {
            var message = order.HasShipped
                ? "Este pedido já foi enviado e não pode mais ser cancelado diretamente. Entre em contato com o suporte para verificar as opções disponíveis."
                : "Este pedido não pode mais ser cancelado por você. Entre em contato com o suporte para verificar as opções disponíveis.";
            throw new BusinessRuleException(message, BusinessRuleCodes.OrderAlreadyShipped);
        }

        if (order is not null)
        {
            await _audit.LogAsync(
                AdminAuditAction.OrderCancelled,
                AuditedEntityType.Order,
                order.Id.ToString(),
                order.OrderNumber,
                $"Pedido #{order.OrderNumber} cancelado.",
                metadata: command.Reason is null ? null : new { command.Reason },
                cancellationToken: cancellationToken);
        }

        await _cancellationService.CancelWithAutoRefundAsync(
            command.OrderId,
            command.Reason,
            isRefund: false,
            cancellationToken);
    }
}
