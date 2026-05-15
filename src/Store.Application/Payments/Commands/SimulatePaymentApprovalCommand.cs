using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Payments.Commands;

public sealed record SimulatePaymentApprovalCommand(Guid PaymentId) : ICommand;

internal sealed class SimulatePaymentApprovalCommandValidator : AbstractValidator<SimulatePaymentApprovalCommand>
{
    public SimulatePaymentApprovalCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}

internal sealed class SimulatePaymentApprovalCommandHandler : ICommandHandler<SimulatePaymentApprovalCommand>
{
    private readonly IPaymentRepository _payments;
    private readonly IOrderRepository _orders;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SimulatePaymentApprovalCommand> _validator;

    public SimulatePaymentApprovalCommandHandler(
        IPaymentRepository payments,
        IOrderRepository orders,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<SimulatePaymentApprovalCommand> validator)
    {
        _payments = payments;
        _orders = orders;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SimulatePaymentApprovalCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var payment = await _payments.GetByIdAsync(command.PaymentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Payment), command.PaymentId);

        var order = await _orders.GetByIdAsync(payment.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), payment.OrderId);

        payment.Approve(_clock.UtcNow);
        order.MarkAsPaid();

        _payments.Update(payment);
        _orders.Update(order);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
