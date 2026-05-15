using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Payments.Commands;

public sealed record CreatePaymentCommand(Guid OrderId, string Method) : ICommand<Guid>;

internal sealed class CreatePaymentCommandValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Method).NotEmpty().MaximumLength(50);
    }
}

internal sealed class CreatePaymentCommandHandler : ICommandHandler<CreatePaymentCommand, Guid>
{
    private readonly IPaymentRepository _payments;
    private readonly IOrderRepository _orders;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreatePaymentCommand> _validator;

    public CreatePaymentCommandHandler(
        IPaymentRepository payments,
        IOrderRepository orders,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<CreatePaymentCommand> validator)
    {
        _payments = payments;
        _orders = orders;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreatePaymentCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        if (order.Status != OrderStatus.Created && order.Status != OrderStatus.AwaitingPayment)
            throw new ValidationException($"Pedido em status '{order.Status}' não aceita novos pagamentos.");

        if (order.Status == OrderStatus.Created)
            order.MarkAsAwaitingPayment();

        var payment = new Payment(order.Id, order.Total, command.Method, _clock.UtcNow);
        _payments.Add(payment);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return payment.Id;
    }
}
