using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Auth.Commands;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Application.Admin.Commands;

/// <summary>
/// Troca de senha pelo próprio admin autenticado — cobre o fluxo de senha
/// temporária (primeiro acesso/reset, quando <c>MustChangePassword=true</c>) e a
/// troca voluntária. Exige a senha atual; limpa a exigência de troca.
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword) : ICommand;

internal sealed class ChangeAdminPasswordCommandValidator
    : AbstractValidator<ChangeAdminPasswordCommand>
{
    private const string StrongPassword =
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,128}$";

    public ChangeAdminPasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty()
            .Matches(StrongPassword)
            .WithMessage("A senha deve ter pelo menos 8 caracteres, incluindo letra maiúscula, minúscula, número e caractere especial.");
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword)
            .WithMessage("As senhas não conferem.");
    }
}

internal sealed class ChangeAdminPasswordCommandHandler
    : ICommandHandler<ChangeAdminPasswordCommand>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAdminUserRepository _admins;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ChangeAdminPasswordCommand> _validator;
    private readonly IPasswordHasher _hasher;

    public ChangeAdminPasswordCommandHandler(
        ICurrentUserService currentUser,
        IAdminUserRepository admins,
        IUnitOfWork unitOfWork,
        IValidator<ChangeAdminPasswordCommand> validator,
        IPasswordHasher hasher)
    {
        _currentUser = currentUser;
        _admins = admins;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _hasher = hasher;
    }

    public async Task HandleAsync(ChangeAdminPasswordCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Usuário não autenticado.");

        var admin = await _admins.GetByIdAsync(adminId, cancellationToken)
            ?? throw new NotFoundException(nameof(AdminUser), adminId);

        if (!admin.HasPassword || !_hasher.Verify(command.CurrentPassword, admin.PasswordHash!))
            throw new InvalidCredentialsException();

        admin.ChangePassword(_hasher.Hash(command.NewPassword));
        _admins.Update(admin);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
