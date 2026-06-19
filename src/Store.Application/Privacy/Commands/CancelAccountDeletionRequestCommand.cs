using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Privacy.Commands;

/// <summary>Cliente cancela a própria solicitação de exclusão enquanto ainda pendente.</summary>
public sealed record CancelAccountDeletionRequestCommand() : ICommand;

internal sealed class CancelAccountDeletionRequestCommandHandler : ICommandHandler<CancelAccountDeletionRequestCommand>
{
    private readonly ICurrentUserService _currentUser;
    private readonly ICustomerRepository _customers;
    private readonly IDataPrivacyRequestRepository _requests;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;

    public CancelAccountDeletionRequestCommandHandler(
        ICurrentUserService currentUser,
        ICustomerRepository customers,
        IDataPrivacyRequestRepository requests,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _customers = customers;
        _requests = requests;
        _clock = clock;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(CancelAccountDeletionRequestCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var pending = await _requests.GetPendingByCustomerAsync(userId, cancellationToken);
        if (pending is null)
            throw new BusinessRuleException("Não há solicitação de exclusão pendente para cancelar.");

        var now = _clock.UtcNow;
        pending.Cancel(now);
        _requests.Update(pending);

        var customer = await _customers.GetByIdAsync(userId, cancellationToken);
        if (customer is not null)
        {
            customer.ClearDeletionRequest();
            _customers.Update(customer);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
