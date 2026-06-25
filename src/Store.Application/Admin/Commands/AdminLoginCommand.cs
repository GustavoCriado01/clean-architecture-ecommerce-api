using FluentValidation;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Dtos;
using Store.Application.Auth.Commands;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Login EXCLUSIVO de usuários administrativos (tabela AdminUsers, separada dos
/// clientes da loja). Bloqueia usuário inativo e nunca revela se o e-mail existe.
/// </summary>
public sealed record AdminLoginCommand(string Email, string Password)
    : ICommand<AuthenticatedAdminDto>;

/// <summary>
/// Lançada quando a senha CONFERE mas a conta administrativa está inativa.
/// A API traduz em 403 com mensagem específica — distinta do 401 genérico de
/// credenciais inválidas. Só é revelada APÓS a verificação bem-sucedida da
/// senha; quem chega aqui já provou conhecer a credencial, então não há
/// enumeração de contas. Resolve o "não consigo logar / login falha" silencioso
/// de um usuário recém-criado que está (ou foi deixado) inativo.
/// </summary>
public sealed class InactiveAdminAccountException : Exception
{
    public InactiveAdminAccountException()
        : base("Sua conta administrativa está inativa. Solicite a um administrador que a reative.") { }
}

internal sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

internal sealed class AdminLoginCommandHandler
    : ICommandHandler<AdminLoginCommand, AuthenticatedAdminDto>
{
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AdminLoginCommand> _validator;
    private readonly IPasswordHasher _hasher;
    private readonly IDateTimeProvider _clock;
    private readonly IAdminAccessLogger _access;
    private readonly AdminLockoutOptions _lockout;

    public AdminLoginCommandHandler(
        IAdminUserRepository admins,
        IUnitOfWork unitOfWork,
        IValidator<AdminLoginCommand> validator,
        IPasswordHasher hasher,
        IDateTimeProvider clock,
        IAdminAccessLogger access,
        IOptions<AdminLockoutOptions> lockout)
    {
        _admins = admins;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _hasher = hasher;
        _clock = clock;
        _access = access;
        _lockout = lockout.Value;
    }

    public async Task<AuthenticatedAdminDto> HandleAsync(
        AdminLoginCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var now = _clock.UtcNow;
        var admin = await _admins.GetByEmailAsync(command.Email, cancellationToken);

        // Usuário inexistente: trabalho de hash fictício (anti-timing) + log + 401.
        if (admin is null)
        {
            _hasher.VerifyDummy(command.Password);
            await _access.LogAsync(AdminAccessEvent.LoginFailed, command.Email,
                reasonCode: "invalid_credentials", cancellationToken: cancellationToken);
            throw new InvalidCredentialsException();
        }

        // Conta bloqueada por brute-force: 401 genérico (não revela o lockout).
        if (admin.IsLockedOut(now))
        {
            _hasher.VerifyDummy(command.Password);
            await _access.LogAsync(AdminAccessEvent.LoginLockedOut, command.Email, admin.Id,
                "locked_out", cancellationToken);
            throw new InvalidCredentialsException();
        }

        // Conta sem senha definida: não há o que verificar — resposta genérica
        // (anti-timing). Não revelamos o estado a quem não tem a credencial.
        if (!admin.HasPassword)
        {
            _hasher.VerifyDummy(command.Password);
            await _access.LogAsync(AdminAccessEvent.LoginBlockedInactive, command.Email, admin.Id,
                "inactive", cancellationToken);
            throw new InvalidCredentialsException();
        }

        // Senha incorreta: conta a falha (pode disparar lockout) e persiste.
        // Vale também para contas INATIVAS — quem não acerta a senha recebe o 401
        // genérico, sem conseguir distinguir "inativa" de "senha errada".
        if (!_hasher.Verify(command.Password, admin.PasswordHash!))
        {
            var lockedNow = admin.RegisterFailedLogin(
                now, _lockout.MaxFailedAttempts, _lockout.Window, _lockout.Lockout);
            _admins.Update(admin);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            await _access.LogAsync(
                lockedNow ? AdminAccessEvent.LoginLockedOut : AdminAccessEvent.LoginFailed,
                command.Email, admin.Id, lockedNow ? "locked_out" : "invalid_credentials",
                cancellationToken);
            throw new InvalidCredentialsException();
        }

        // Senha CORRETA porém conta inativa: agora podemos informar o motivo real.
        // Quem chegou aqui provou conhecer a senha (sem enumeração), então damos
        // uma mensagem específica para o admin diagnosticar e reativar a conta.
        if (!admin.IsActive)
        {
            await _access.LogAsync(AdminAccessEvent.LoginBlockedInactive, command.Email, admin.Id,
                "inactive", cancellationToken);
            throw new InactiveAdminAccountException();
        }

        // 2FA ativo: a senha está correta, mas o login só conclui após o segundo
        // fator. NÃO registramos o login ainda — a API emite um desafio e a
        // conclusão acontece em VerifyAdminTwoFactorCommand.
        if (admin.TwoFactorEnabled)
            return AuthenticatedAdminDto.From(admin);

        admin.RegisterLogin(now);
        _admins.Update(admin);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _access.LogAsync(AdminAccessEvent.LoginSucceeded, command.Email, admin.Id,
            cancellationToken: cancellationToken);

        return AuthenticatedAdminDto.From(admin);
    }
}
