using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Dtos;
using Store.Application.Auth.Commands;
using Store.Domain.Admin;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Segunda etapa do login admin: valida o código 2FA (TOTP ou backup) do desafio
/// emitido após a senha correta. Só aqui o login é concluído (RegisterLogin) e a
/// sessão definitiva é emitida pela API.
/// </summary>
public sealed record VerifyAdminTwoFactorCommand(Guid AdminId, string Code)
    : ICommand<AuthenticatedAdminDto>;

internal sealed class VerifyAdminTwoFactorCommandValidator : AbstractValidator<VerifyAdminTwoFactorCommand>
{
    public VerifyAdminTwoFactorCommandValidator()
    {
        RuleFor(x => x.AdminId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty();
    }
}

internal sealed class VerifyAdminTwoFactorCommandHandler
    : ICommandHandler<VerifyAdminTwoFactorCommand, AuthenticatedAdminDto>
{
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<VerifyAdminTwoFactorCommand> _validator;
    private readonly ITotpService _totp;
    private readonly IPasswordHasher _hasher;
    private readonly IDateTimeProvider _clock;
    private readonly IAdminAccessLogger _access;

    public VerifyAdminTwoFactorCommandHandler(
        IAdminUserRepository admins, IUnitOfWork unitOfWork, IValidator<VerifyAdminTwoFactorCommand> validator,
        ITotpService totp, IPasswordHasher hasher, IDateTimeProvider clock, IAdminAccessLogger access)
    {
        _admins = admins;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _totp = totp;
        _hasher = hasher;
        _clock = clock;
        _access = access;
    }

    public async Task<AuthenticatedAdminDto> HandleAsync(VerifyAdminTwoFactorCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var now = _clock.UtcNow;
        var admin = await _admins.GetByIdAsync(command.AdminId, cancellationToken);

        // Desafio inválido / conta sumiu ou desativada no meio do fluxo: genérico.
        if (admin is null || !admin.TwoFactorEnabled || !admin.IsActive)
            throw new InvalidCredentialsException();

        if (!TwoFactorCodes.VerifyAndConsume(admin, command.Code, _totp, _hasher, now))
        {
            await _access.LogAsync(AdminAccessEvent.LoginFailed, admin.Email.Value, admin.Id,
                "invalid_2fa_code", cancellationToken);
            throw new InvalidTwoFactorCodeException();
        }

        admin.RegisterLogin(now);
        _admins.Update(admin);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _access.LogAsync(AdminAccessEvent.LoginSucceeded, admin.Email.Value, admin.Id,
            cancellationToken: cancellationToken);

        return AuthenticatedAdminDto.From(admin);
    }
}
