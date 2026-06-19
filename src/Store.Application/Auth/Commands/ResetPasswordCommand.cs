using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Exceptions;

namespace Store.Application.Auth.Commands;

/// <summary>
/// BUGFIX SPRINT — recuperação de senha. Recebe e-mail + código + nova senha,
/// valida o token via aggregate (Customer.ResetPassword) e troca o hash. O
/// token é de uso único: após sucesso o aggregate o invalida.
/// </summary>
public sealed record ResetPasswordCommand(
    string Email,
    string Code,
    string Password,
    string ConfirmPassword) : ICommand;

internal sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    private const string StrongPassword =
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,128}$";

    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Code).NotEmpty().Length(4, 10);
        RuleFor(x => x.Password).NotEmpty()
            .Matches(StrongPassword)
            .WithMessage("A senha deve ter pelo menos 8 caracteres, incluindo letra maiúscula, minúscula, número e caractere especial.");
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password)
            .WithMessage("As senhas não conferem.");
    }
}

internal sealed class ResetPasswordCommandHandler : ICommandHandler<ResetPasswordCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _hasher;
    private readonly IValidator<ResetPasswordCommand> _validator;

    public ResetPasswordCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IPasswordHasher hasher,
        IValidator<ResetPasswordCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _hasher = hasher;
        _validator = validator;
    }

    public async Task HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByEmailAsync(command.Email, cancellationToken)
            ?? throw new ValidationException("Código inválido ou expirado.");

        var newHash = _hasher.Hash(command.Password);
        try
        {
            customer.ResetPassword(command.Code, newHash);
        }
        catch (DomainException ex)
        {
            // Mantém a mensagem do domínio (já é genérica em "Código inválido /
            // expirado / sem código ativo") — devolvemos como 400 ValidationException.
            throw new ValidationException(ex.Message);
        }

        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
