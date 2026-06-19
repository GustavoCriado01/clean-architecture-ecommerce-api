using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Privacy.Commands;

/// <summary>Cliente autenticado liga/desliga o consentimento de marketing (LGPD).</summary>
public sealed record UpdateMarketingConsentCommand(bool Accepts) : ICommand;

internal sealed class UpdateMarketingConsentCommandHandler : ICommandHandler<UpdateMarketingConsentCommand>
{
    private readonly ICurrentUserService _currentUser;
    private readonly ICustomerRepository _customers;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMarketingConsentCommandHandler(
        ICurrentUserService currentUser,
        ICustomerRepository customers,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _customers = customers;
        _clock = clock;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(UpdateMarketingConsentCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var customer = await _customers.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), userId);

        if (customer.IsAnonymized)
            throw new BusinessRuleException("Conta desativada.");

        customer.SetMarketingEmailConsent(command.Accepts, _clock.UtcNow);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
