using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Orders;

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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ChangeOrderStatusCommand> _validator;

    public ChangeOrderStatusCommandHandler(
        IOrderRepository orders,
        IUnitOfWork unitOfWork,
        IValidator<ChangeOrderStatusCommand> validator)
    {
        _orders = orders;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        switch (command.NewStatus)
        {
            case OrderStatus.AwaitingPayment: order.MarkAsAwaitingPayment(); break;
            case OrderStatus.Paid: order.MarkAsPaid(); break;
            case OrderStatus.Preparing: order.StartPreparing(); break;
            case OrderStatus.Shipped: order.Ship(); break;
            case OrderStatus.Delivered: order.MarkAsDelivered(); break;
            case OrderStatus.Refunded: order.Refund(); break;
            case OrderStatus.Canceled: order.Cancel(); break;
            default:
                throw new ValidationException($"Status '{command.NewStatus}' não pode ser definido por ChangeOrderStatus.");
        }

        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
