using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Admin;
using Store.Domain.Auditing;
using Store.Domain.ValueObjects;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Edita nome, e-mail e role de um usuário admin (status é alterado por
/// <see cref="SetAdminUserActiveCommand"/>). Mantém a invariante "1 usuário = 1 role"
/// e impede rebaixar o ÚLTIMO Administrator ativo (deixaria o sistema sem admin).
/// </summary>
public sealed record UpdateAdminUserCommand(Guid Id, string Name, string Email, AdminRole Role)
    : ICommand;

internal sealed class UpdateAdminUserCommandValidator : AbstractValidator<UpdateAdminUserCommand>
{
    public UpdateAdminUserCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.Role).IsInEnum().WithMessage("Perfil administrativo inválido.");
    }
}

internal sealed class UpdateAdminUserCommandHandler : ICommandHandler<UpdateAdminUserCommand>
{
    private readonly IAdminUserRepository _admins;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateAdminUserCommand> _validator;

    public UpdateAdminUserCommandHandler(
        IAdminUserRepository admins,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<UpdateAdminUserCommand> validator)
    {
        _admins = admins;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateAdminUserCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var admin = await _admins.GetByIdAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), command.Id);

        // Rebaixar o último Administrator ativo deixaria o sistema sem admin.
        var demotingActiveAdministrator =
            admin.Role == AdminRole.Administrator && admin.IsActive && command.Role != AdminRole.Administrator;
        if (demotingActiveAdministrator &&
            await _admins.CountActiveAdministratorsAsync(cancellationToken) <= 1)
        {
            throw new BusinessRuleException(
                "Não é possível alterar a role: o sistema ficaria sem nenhum Administrador ativo.");
        }

        var newEmail = new Email(command.Email);
        if (newEmail != admin.Email &&
            await _admins.ExistsByEmailAsync(newEmail.Value, cancellationToken))
        {
            throw new ValidationException($"Já existe usuário admin com o e-mail '{newEmail.Value}'.");
        }

        var nameBefore = admin.Name;
        var emailBefore = admin.Email.Value;
        var roleBefore = admin.Role;

        admin.Rename(command.Name);
        admin.ChangeEmail(newEmail);
        admin.ChangeRole(command.Role);

        _admins.Update(admin);

        await _audit.LogAsync(
            AdminAuditAction.AdminUserUpdated,
            AuditedEntityType.AdminUser,
            admin.Id.ToString(),
            admin.Name,
            $"Usuário admin \"{admin.Name}\" atualizado.",
            before: new { Name = nameBefore, Email = emailBefore, Role = roleBefore },
            after: new { admin.Name, Email = admin.Email.Value, admin.Role },
            cancellationToken: cancellationToken);

        // Troca de role gera evento dedicado (relevante para segurança).
        if (roleBefore != command.Role)
        {
            await _audit.LogAsync(
                AdminAuditAction.AdminUserRoleChanged,
                AuditedEntityType.AdminUser,
                admin.Id.ToString(),
                admin.Name,
                $"Perfil de \"{admin.Name}\" alterado de {roleBefore} para {command.Role}.",
                before: new { Role = roleBefore },
                after: new { Role = command.Role },
                cancellationToken: cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
