using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Admin;
using Store.Domain.Auditing;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Ativa/desativa um usuário admin (preferimos desativação a exclusão física).
/// Desativar o ÚLTIMO Administrator ativo é bloqueado — o sistema nunca pode
/// ficar sem nenhum Administrador ativo. Usuário inativo não consegue logar.
/// </summary>
public sealed record SetAdminUserActiveCommand(Guid Id, bool IsActive) : ICommand;

internal sealed class SetAdminUserActiveCommandValidator : AbstractValidator<SetAdminUserActiveCommand>
{
    public SetAdminUserActiveCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

internal sealed class SetAdminUserActiveCommandHandler : ICommandHandler<SetAdminUserActiveCommand>
{
    private readonly IAdminUserRepository _admins;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetAdminUserActiveCommand> _validator;

    public SetAdminUserActiveCommandHandler(
        IAdminUserRepository admins,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<SetAdminUserActiveCommand> validator)
    {
        _admins = admins;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SetAdminUserActiveCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var admin = await _admins.GetByIdAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), command.Id);

        if (admin.IsActive == command.IsActive)
            return; // idempotente

        if (!command.IsActive &&
            admin.Role == AdminRole.Administrator &&
            await _admins.CountActiveAdministratorsAsync(cancellationToken) <= 1)
        {
            throw new BusinessRuleException(
                "Não é possível desativar: o sistema ficaria sem nenhum Administrador ativo.");
        }

        if (command.IsActive) admin.Activate();
        else admin.Deactivate();

        _admins.Update(admin);

        await _audit.LogAsync(
            command.IsActive ? AdminAuditAction.AdminUserActivated : AdminAuditAction.AdminUserDeactivated,
            AuditedEntityType.AdminUser,
            admin.Id.ToString(),
            admin.Name,
            $"Usuário admin \"{admin.Name}\" {(command.IsActive ? "ativado" : "desativado")}.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
