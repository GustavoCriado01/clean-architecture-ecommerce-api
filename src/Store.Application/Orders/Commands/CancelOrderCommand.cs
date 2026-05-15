using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Orders;

namespace Store.Application.Orders.Commands;

public sealed record CancelOrderCommand(Guid OrderId, string? Reason = null) : ICommand;

internal sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class CancelOrderCommandHandler : ICommandHandler<CancelOrderCommand>
{
    private readonly IOrderRepository _orders;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CancelOrderCommand> _validator;

    public CancelOrderCommandHandler(
        IOrderRepository orders,
        IUnitOfWork unitOfWork,
        IValidator<CancelOrderCommand> validator)
    {
        _orders = orders;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        order.Cancel(command.Reason);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
