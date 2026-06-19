using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Services;
using Store.Application.Common;
using Store.Domain.Admin;
using Store.Domain.Auditing;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Reset de senha de um usuário admin por um Administrator: gera nova senha
/// temporária (exibida uma única vez) e exige troca no próximo acesso.
/// </summary>
public sealed record ResetAdminPasswordCommand(Guid Id) : ICommand<AdminPasswordResetDto>;

internal sealed class ResetAdminPasswordCommandValidator : AbstractValidator<ResetAdminPasswordCommand>
{
    public ResetAdminPasswordCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

internal sealed class ResetAdminPasswordCommandHandler
    : ICommandHandler<ResetAdminPasswordCommand, AdminPasswordResetDto>
{
    private readonly IAdminUserRepository _admins;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ResetAdminPasswordCommand> _validator;
    private readonly IPasswordHasher _hasher;

    public ResetAdminPasswordCommandHandler(
        IAdminUserRepository admins,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<ResetAdminPasswordCommand> validator,
        IPasswordHasher hasher)
    {
        _admins = admins;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _hasher = hasher;
    }

    public async Task<AdminPasswordResetDto> HandleAsync(
        ResetAdminPasswordCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var admin = await _admins.GetByIdAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), command.Id);

        var temporaryPassword = TemporaryPasswordGenerator.Generate();
        admin.SetTemporaryPassword(_hasher.Hash(temporaryPassword));

        _admins.Update(admin);

        // Registramos só o fato — NUNCA a senha temporária.
        await _audit.LogAsync(
            AdminAuditAction.AdminUserPasswordReset,
            AuditedEntityType.AdminUser,
            admin.Id.ToString(),
            admin.Name,
            $"Senha do usuário admin \"{admin.Name}\" redefinida (senha temporária gerada).",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new AdminPasswordResetDto(admin.Id, temporaryPassword);
    }
}
