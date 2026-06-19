using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Domain.Auditing;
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
    private readonly IInventoryReservationService _reservations;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SimulatePaymentRefusalCommand> _validator;

    public SimulatePaymentRefusalCommandHandler(
        IPaymentRepository payments,
        IInventoryReservationService reservations,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<SimulatePaymentRefusalCommand> validator)
    {
        _payments = payments;
        _reservations = reservations;
        _audit = audit;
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

        // Pagamento recusado: libera as reservas ativas (devolve disponibilidade).
        await _reservations.ReleaseReservationsAsync(payment.OrderId, orderNumber: null, cancellationToken);

        await _audit.LogAsync(
            AdminAuditAction.PaymentStatusChanged,
            AuditedEntityType.Payment,
            payment.Id.ToString(),
            null,
            "Pagamento recusado.",
            after: new { Status = "Refused" },
            metadata: new { command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
