using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Customers;

namespace Store.Application.Customers.Commands;

/// <summary>
/// Restaura um cliente removido logicamente (ADR-038). Bloqueia se o e-mail já
/// estiver em uso por outro cliente ativo. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record RestoreCustomerCommand(Guid CustomerId) : ICommand;

internal sealed class RestoreCustomerCommandValidator : AbstractValidator<RestoreCustomerCommand>
{
    public RestoreCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}

internal sealed class RestoreCustomerCommandHandler : ICommandHandler<RestoreCustomerCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RestoreCustomerCommand> _validator;

    public RestoreCustomerCommandHandler(
        ICustomerRepository customers,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RestoreCustomerCommand> validator)
    {
        _customers = customers;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RestoreCustomerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        // ExistsByEmailAsync ignora removidos: true apenas se OUTRO cliente ativo
        // já usa o e-mail (ADR-038).
        if (await _customers.ExistsByEmailAsync(customer.Email.Value, cancellationToken))
            throw new BusinessRuleException(
                $"Não é possível restaurar: o e-mail \"{customer.Email.Value}\" já está em uso por outro cliente ativo.");

        customer.Restore(adminId, _clock.UtcNow);
        _customers.Update(customer);

        await _audit.LogAsync(
            AdminAuditAction.CustomerRestored,
            AuditedEntityType.Customer,
            customer.Id.ToString(),
            customer.Name,
            $"Cliente \"{customer.Name}\" restaurado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
