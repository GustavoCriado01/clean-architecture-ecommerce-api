using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Application.PaymentMethods.Commands;

public sealed record SetDefaultPaymentMethodCommand(Guid Id, Guid OwnerId, bool IsAdmin) : ICommand;

internal sealed class SetDefaultPaymentMethodCommandValidator : AbstractValidator<SetDefaultPaymentMethodCommand>
{
    public SetDefaultPaymentMethodCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.OwnerId).NotEmpty();
    }
}

internal sealed class SetDefaultPaymentMethodCommandHandler : ICommandHandler<SetDefaultPaymentMethodCommand>
{
    private readonly ISavedPaymentMethodRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetDefaultPaymentMethodCommand> _validator;
    private readonly IDateTimeProvider _clock;

    public SetDefaultPaymentMethodCommandHandler(
        ISavedPaymentMethodRepository repo,
        IUnitOfWork unitOfWork,
        IValidator<SetDefaultPaymentMethodCommand> validator,
        IDateTimeProvider clock)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _clock = clock;
    }

    public async Task HandleAsync(SetDefaultPaymentMethodCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var target = await _repo.GetByIdAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(SavedPaymentMethod), command.Id);

        if (!command.IsAdmin && target.CustomerId != command.OwnerId)
            throw new UnauthorizedAccessException("Cartão pertence a outro cliente.");

        if (target.IsDefault) return; // idempotente

        var all = await _repo.ListByCustomerAsync(target.CustomerId, cancellationToken);
        foreach (var other in all.Where(o => o.IsDefault && o.Id != target.Id))
        {
            other.UnmarkDefault(_clock.UtcNow);
            _repo.Update(other);
        }

        target.MarkAsDefault(_clock.UtcNow);
        _repo.Update(target);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
