using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Orders;

namespace Store.Application.Orders.Commands;

public sealed record SetOrderTrackingCodeCommand(Guid OrderId, string TrackingCode) : ICommand;

internal sealed class SetOrderTrackingCodeCommandValidator : AbstractValidator<SetOrderTrackingCodeCommand>
{
    public SetOrderTrackingCodeCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.TrackingCode).NotEmpty().MaximumLength(100);
    }
}

internal sealed class SetOrderTrackingCodeCommandHandler : ICommandHandler<SetOrderTrackingCodeCommand>
{
    private readonly IOrderRepository _orders;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetOrderTrackingCodeCommand> _validator;

    public SetOrderTrackingCodeCommandHandler(
        IOrderRepository orders,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<SetOrderTrackingCodeCommand> validator)
    {
        _orders = orders;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SetOrderTrackingCodeCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        order.SetTrackingCode(command.TrackingCode);
        _orders.Update(order);

        await _audit.LogAsync(
            AdminAuditAction.TrackingUpdated,
            AuditedEntityType.Order,
            order.Id.ToString(),
            order.OrderNumber,
            $"Código de rastreio do pedido #{order.OrderNumber} atualizado para {command.TrackingCode}.",
            after: new { command.TrackingCode },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
