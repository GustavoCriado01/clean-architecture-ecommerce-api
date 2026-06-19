using FluentValidation;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Privacy;

namespace Store.Application.Privacy.Commands;

/// <summary>
/// Cliente solicita a exclusão da própria conta (LGPD, ADR-045). Fluxo com aprovação
/// do Admin: cria uma <see cref="DataPrivacyRequest"/> pendente. Exige a frase de
/// confirmação (validada também no backend — não confia só no modal).
/// </summary>
public sealed record RequestAccountDeletionCommand(string ConfirmationPhrase) : ICommand<Guid>;

internal sealed class RequestAccountDeletionCommandValidator : AbstractValidator<RequestAccountDeletionCommand>
{
    public RequestAccountDeletionCommandValidator()
    {
        RuleFor(x => x.ConfirmationPhrase).NotEmpty().WithMessage("Digite a frase de confirmação.");
    }
}

internal sealed class RequestAccountDeletionCommandHandler : ICommandHandler<RequestAccountDeletionCommand, Guid>
{
    private readonly ICurrentUserService _currentUser;
    private readonly ICustomerRepository _customers;
    private readonly IDataPrivacyRequestRepository _requests;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RequestAccountDeletionCommand> _validator;
    private readonly PrivacyOptions _options;

    public RequestAccountDeletionCommandHandler(
        ICurrentUserService currentUser,
        ICustomerRepository customers,
        IDataPrivacyRequestRepository requests,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RequestAccountDeletionCommand> validator,
        IOptions<PrivacyOptions> options)
    {
        _currentUser = currentUser;
        _customers = customers;
        _requests = requests;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _options = options.Value;
    }

    public async Task<Guid> HandleAsync(RequestAccountDeletionCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var customer = await _customers.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), userId);

        if (customer.IsAnonymized)
            throw new BusinessRuleException("Conta desativada.");

        // Confirmação reforçada validada no backend.
        if (!string.Equals(
                command.ConfirmationPhrase.Trim(),
                _options.DeletionConfirmationPhrase.Trim(),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(
                $"Confirmação inválida. Digite \"{_options.DeletionConfirmationPhrase}\" para solicitar a exclusão.",
                BusinessRuleCodes.ConfirmationRequired);
        }

        // No máximo uma solicitação pendente (índice único parcial é a defesa final).
        var existing = await _requests.GetPendingByCustomerAsync(userId, cancellationToken);
        if (existing is not null)
            return existing.Id;

        var now = _clock.UtcNow;
        var request = DataPrivacyRequest.Open(
            customer.Id,
            DataPrivacyRequestType.AccountDeletion,
            customer.Name,
            customer.Email.Value,
            now);
        _requests.Add(request);

        customer.MarkDeletionRequested(now);
        _customers.Update(customer);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return request.Id;
    }
}
