using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Application.PaymentMethods.Commands;

public sealed record DeletePaymentMethodCommand(Guid Id, Guid OwnerId, bool IsAdmin) : ICommand;

internal sealed class DeletePaymentMethodCommandValidator : AbstractValidator<DeletePaymentMethodCommand>
{
    public DeletePaymentMethodCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.OwnerId).NotEmpty();
    }
}

internal sealed class DeletePaymentMethodCommandHandler : ICommandHandler<DeletePaymentMethodCommand>
{
    private readonly ISavedPaymentMethodRepository _repo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeletePaymentMethodCommand> _validator;

    public DeletePaymentMethodCommandHandler(
        ISavedPaymentMethodRepository repo,
        IUnitOfWork unitOfWork,
        IValidator<DeletePaymentMethodCommand> validator)
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeletePaymentMethodCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var method = await _repo.GetByIdAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(SavedPaymentMethod), command.Id);

        // Anti-IDOR: só o dono (ou admin) pode excluir.
        if (!command.IsAdmin && method.CustomerId != command.OwnerId)
            throw new UnauthorizedAccessException("Cartão pertence a outro cliente.");

        _repo.Remove(method);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
