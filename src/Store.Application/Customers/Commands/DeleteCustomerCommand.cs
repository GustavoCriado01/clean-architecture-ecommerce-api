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
/// Delete lógico de cliente (ADR-038). Bloqueia login e novas compras; preserva
/// pedidos antigos e snapshots. NÃO é anonimização LGPD (evolução futura). Apenas
/// Administrador (RBAC na API).
/// </summary>
public sealed record DeleteCustomerCommand(Guid CustomerId, string? Reason = null) : ICommand;

internal sealed class DeleteCustomerCommandValidator : AbstractValidator<DeleteCustomerCommand>
{
    public DeleteCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class DeleteCustomerCommandHandler : ICommandHandler<DeleteCustomerCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeleteCustomerCommand> _validator;

    public DeleteCustomerCommandHandler(
        ICustomerRepository customers,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<DeleteCustomerCommand> validator)
    {
        _customers = customers;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeleteCustomerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        customer.SoftDelete(adminId, command.Reason, _clock.UtcNow);
        _customers.Update(customer);

        await _audit.LogAsync(
            AdminAuditAction.CustomerSoftDeleted,
            AuditedEntityType.Customer,
            customer.Id.ToString(),
            customer.Name,
            $"Cliente \"{customer.Name}\" removido logicamente (login e compras bloqueados).",
            before: new { customer.Name, Email = customer.Email.Value },
            metadata: command.Reason is null ? null : new { reason = command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
