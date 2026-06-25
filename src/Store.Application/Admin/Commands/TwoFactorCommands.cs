using System.Security.Cryptography;
using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Dtos;
using Store.Application.Common;
using Store.Domain.Admin;
using Store.Domain.Auditing;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Lançada quando um código de verificação 2FA (TOTP ou backup) é inválido,
/// expirado ou já utilizado. A API traduz em 401 com uma mensagem específica —
/// distinta do "Erro de validação" genérico que confundia o usuário.
/// </summary>
public sealed class InvalidTwoFactorCodeException : Exception
{
    public InvalidTwoFactorCodeException()
        : base("Código de verificação inválido ou expirado. Use o código atual do app autenticador (ou um código de backup).") { }
}

// ---------------------------------------------------------------- helper ----

/// <summary>Geração e verificação dos códigos do 2FA (TOTP + backup).</summary>
internal static class TwoFactorCodes
{
    public const string Issuer = "Store Admin";
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; // sem O/0/I/1/L
    private const int BackupCodeLength = 8;
    private const int BackupCodeCount = 10;

    public static string Normalize(string? code) =>
        new(((code ?? string.Empty).Where(char.IsLetterOrDigit)).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Valida TOTP ou um código de backup; consome o backup se usado.</summary>
    public static bool VerifyAndConsume(
        AdminUser admin, string code, ITotpService totp, IPasswordHasher hasher, DateTime now)
    {
        if (admin.TwoFactorSecret is not null && totp.VerifyCode(admin.TwoFactorSecret, code, now))
            return true;

        var normalized = Normalize(code);
        if (normalized.Length == 0) return false;

        var backup = admin.BackupCodes.FirstOrDefault(c => !c.IsUsed && hasher.Verify(normalized, c.CodeHash));
        if (backup is null) return false;

        admin.ConsumeBackupCode(backup, now);
        return true;
    }

    public static (IReadOnlyList<string> Plain, List<AdminTwoFactorBackupCode> Entities) Generate(
        Guid adminId, IPasswordHasher hasher, DateTime now)
    {
        var plain = new List<string>(BackupCodeCount);
        var entities = new List<AdminTwoFactorBackupCode>(BackupCodeCount);
        for (var i = 0; i < BackupCodeCount; i++)
        {
            var raw = RandomCode();
            plain.Add($"{raw[..4]}-{raw[4..]}");                       // exibido XXXX-XXXX
            entities.Add(new AdminTwoFactorBackupCode(adminId, hasher.Hash(raw), now)); // hash do bruto
        }
        return (plain, entities);
    }

    private static string RandomCode()
    {
        var chars = new char[BackupCodeLength];
        for (var i = 0; i < BackupCodeLength; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}

// ------------------------------------------------------------- setup --------

/// <summary>Inicia a configuração do 2FA do admin autenticado: gera o segredo TOTP.</summary>
public sealed record StartTwoFactorSetupCommand : ICommand<TwoFactorSetupDto>;

internal sealed class StartTwoFactorSetupCommandHandler
    : ICommandHandler<StartTwoFactorSetupCommand, TwoFactorSetupDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITotpService _totp;

    public StartTwoFactorSetupCommandHandler(
        ICurrentUserService currentUser, IAdminUserRepository admins, IUnitOfWork unitOfWork, ITotpService totp)
    {
        _currentUser = currentUser;
        _admins = admins;
        _unitOfWork = unitOfWork;
        _totp = totp;
    }

    public async Task<TwoFactorSetupDto> HandleAsync(StartTwoFactorSetupCommand command, CancellationToken cancellationToken)
    {
        var adminId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Usuário não autenticado.");
        var admin = await _admins.GetByIdAsync(adminId, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), adminId);

        var secret = _totp.GenerateSecret();
        admin.StartTwoFactorSetup(secret); // lança se já estiver ativo
        _admins.Update(admin);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var uri = _totp.BuildOtpAuthUri(secret, admin.Email.Value, TwoFactorCodes.Issuer);
        return new TwoFactorSetupDto(secret, uri);
    }
}

// ------------------------------------------------------------- confirm ------

/// <summary>Confirma e ATIVA o 2FA validando um código do app; devolve os backups.</summary>
public sealed record ConfirmTwoFactorSetupCommand(string Code) : ICommand<TwoFactorConfirmedDto>;

internal sealed class ConfirmTwoFactorSetupCommandValidator : AbstractValidator<ConfirmTwoFactorSetupCommand>
{
    public ConfirmTwoFactorSetupCommandValidator() => RuleFor(x => x.Code).NotEmpty();
}

internal sealed class ConfirmTwoFactorSetupCommandHandler
    : ICommandHandler<ConfirmTwoFactorSetupCommand, TwoFactorConfirmedDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ConfirmTwoFactorSetupCommand> _validator;
    private readonly ITotpService _totp;
    private readonly IPasswordHasher _hasher;
    private readonly IDateTimeProvider _clock;
    private readonly IAdminAuditLogger _audit;

    public ConfirmTwoFactorSetupCommandHandler(
        ICurrentUserService currentUser, IAdminUserRepository admins, IUnitOfWork unitOfWork,
        IValidator<ConfirmTwoFactorSetupCommand> validator, ITotpService totp, IPasswordHasher hasher,
        IDateTimeProvider clock, IAdminAuditLogger audit)
    {
        _currentUser = currentUser;
        _admins = admins;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _totp = totp;
        _hasher = hasher;
        _clock = clock;
        _audit = audit;
    }

    public async Task<TwoFactorConfirmedDto> HandleAsync(ConfirmTwoFactorSetupCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Usuário não autenticado.");
        var admin = await _admins.GetByIdAsync(adminId, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), adminId);

        if (admin.TwoFactorEnabled)
            throw new BusinessRuleException("A verificação em duas etapas já está ativa.");
        if (string.IsNullOrWhiteSpace(admin.TwoFactorSecret))
            throw new BusinessRuleException("Inicie a configuração do 2FA antes de confirmar.");

        if (!_totp.VerifyCode(admin.TwoFactorSecret, command.Code, _clock.UtcNow))
            throw new InvalidTwoFactorCodeException();

        var (plain, entities) = TwoFactorCodes.Generate(admin.Id, _hasher, _clock.UtcNow);
        admin.EnableTwoFactor(entities);
        _admins.Update(admin);

        await _audit.LogAsync(
            AdminAuditAction.AdminTwoFactorEnabled, AuditedEntityType.AdminUser,
            admin.Id.ToString(), admin.Name, $"2FA ativado para \"{admin.Name}\".",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new TwoFactorConfirmedDto(plain);
    }
}

// ------------------------------------------------------------- disable ------

/// <summary>Desativa o 2FA do admin autenticado após validar um código (TOTP ou backup).</summary>
public sealed record DisableTwoFactorCommand(string Code) : ICommand;

internal sealed class DisableTwoFactorCommandValidator : AbstractValidator<DisableTwoFactorCommand>
{
    public DisableTwoFactorCommandValidator() => RuleFor(x => x.Code).NotEmpty();
}

internal sealed class DisableTwoFactorCommandHandler : ICommandHandler<DisableTwoFactorCommand>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DisableTwoFactorCommand> _validator;
    private readonly ITotpService _totp;
    private readonly IPasswordHasher _hasher;
    private readonly IDateTimeProvider _clock;
    private readonly IAdminAuditLogger _audit;

    public DisableTwoFactorCommandHandler(
        ICurrentUserService currentUser, IAdminUserRepository admins, IUnitOfWork unitOfWork,
        IValidator<DisableTwoFactorCommand> validator, ITotpService totp, IPasswordHasher hasher,
        IDateTimeProvider clock, IAdminAuditLogger audit)
    {
        _currentUser = currentUser;
        _admins = admins;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _totp = totp;
        _hasher = hasher;
        _clock = clock;
        _audit = audit;
    }

    public async Task HandleAsync(DisableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Usuário não autenticado.");
        var admin = await _admins.GetByIdAsync(adminId, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), adminId);

        if (!admin.TwoFactorEnabled)
            throw new BusinessRuleException("A verificação em duas etapas não está ativa.");

        if (!TwoFactorCodes.VerifyAndConsume(admin, command.Code, _totp, _hasher, _clock.UtcNow))
            throw new InvalidTwoFactorCodeException();

        admin.DisableTwoFactor();
        _admins.Update(admin);

        await _audit.LogAsync(
            AdminAuditAction.AdminTwoFactorDisabled, AuditedEntityType.AdminUser,
            admin.Id.ToString(), admin.Name, $"2FA desativado para \"{admin.Name}\".",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
