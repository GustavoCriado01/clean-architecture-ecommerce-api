using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Application.Payments.Commands;

public sealed record SimulatePaymentRefusalCommand(Guid PaymentId, string Reason) : ICommand;

internal sealed class SimulatePaymentRefusalCommandValidator : AbstractValidator<SimulatePaymentRefusalCommand>
{
    public SimulatePaymentRefusalCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class SimulatePaymentRefusalCommandHandler : ICommandHandler<SimulatePaymentRefusalCommand>
{
    private readonly IPaymentRepository _payments;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SimulatePaymentRefusalCommand> _validator;

    public SimulatePaymentRefusalCommandHandler(
        IPaymentRepository payments,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<SimulatePaymentRefusalCommand> validator)
    {
        _payments = payments;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SimulatePaymentRefusalCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var payment = await _payments.GetByIdAsync(command.PaymentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Payment), command.PaymentId);

        payment.Refuse(command.Reason, _clock.UtcNow);
        _payments.Update(payment);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
