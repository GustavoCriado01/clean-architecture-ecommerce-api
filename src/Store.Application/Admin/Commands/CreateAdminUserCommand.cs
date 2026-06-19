using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Services;
using Store.Domain.Admin;
using Store.Domain.Auditing;
using Store.Domain.ValueObjects;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Cria um usuário admin com EXATAMENTE uma role. Gera uma senha temporária
/// (exibida uma única vez) e marca troca obrigatória no primeiro acesso.
/// Restrito a Administrator pela policy do endpoint (Permission.ManageAdminUsers).
/// </summary>
public sealed record CreateAdminUserCommand(string Name, string Email, AdminRole Role)
    : ICommand<AdminUserCreatedDto>;

internal sealed class CreateAdminUserCommandValidator : AbstractValidator<CreateAdminUserCommand>
{
    public CreateAdminUserCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.Role).IsInEnum().WithMessage("Perfil administrativo inválido.");
    }
}

internal sealed class CreateAdminUserCommandHandler
    : ICommandHandler<CreateAdminUserCommand, AdminUserCreatedDto>
{
    private readonly IAdminUserRepository _admins;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateAdminUserCommand> _validator;
    private readonly IPasswordHasher _hasher;

    public CreateAdminUserCommandHandler(
        IAdminUserRepository admins,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<CreateAdminUserCommand> validator,
        IPasswordHasher hasher)
    {
        _admins = admins;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _hasher = hasher;
    }

    public async Task<AdminUserCreatedDto> HandleAsync(
        CreateAdminUserCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var email = new Email(command.Email);
        if (await _admins.ExistsByEmailAsync(email.Value, cancellationToken))
            throw new ValidationException($"Já existe usuário admin com o e-mail '{email.Value}'.");

        var admin = new AdminUser(command.Name, email, command.Role);
        var temporaryPassword = TemporaryPasswordGenerator.Generate();
        admin.SetTemporaryPassword(_hasher.Hash(temporaryPassword));

        _admins.Add(admin);

        // NUNCA registramos a senha temporária — apenas o fato.
        await _audit.LogAsync(
            AdminAuditAction.AdminUserCreated,
            AuditedEntityType.AdminUser,
            admin.Id.ToString(),
            admin.Name,
            $"Usuário admin \"{admin.Name}\" ({admin.Email.Value}) criado com perfil {command.Role}.",
            after: new { admin.Name, Email = admin.Email.Value, command.Role },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new AdminUserCreatedDto(AdminUserDto.From(admin), temporaryPassword);
    }
}
