using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Auth.Dtos;

namespace Store.Application.Auth.Commands;

public sealed record LoginCommand(string Email, string Password)
    : ICommand<AuthenticatedUserDto>;

/// <summary>
/// Thrown when credentials don't match a known active user. The API layer
/// translates this into a 401 with a generic message — we never tell the
/// client whether the email exists vs the password is wrong.
/// </summary>
public sealed class InvalidCredentialsException : Exception
{
    public InvalidCredentialsException() : base("Credenciais inválidas.") { }
}

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

internal sealed class LoginCommandHandler : ICommandHandler<LoginCommand, AuthenticatedUserDto>
{
    private readonly ICustomerRepository _customers;
    private readonly IValidator<LoginCommand> _validator;
    private readonly IPasswordHasher _hasher;
    private readonly IDateTimeProvider _clock;

    public LoginCommandHandler(
        ICustomerRepository customers,
        IValidator<LoginCommand> validator,
        IPasswordHasher hasher,
        IDateTimeProvider clock)
    {
        _customers = customers;
        _validator = validator;
        _hasher = hasher;
        _clock = clock;
    }

    public async Task<AuthenticatedUserDto> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByEmailAsync(command.Email, cancellationToken);

        // Anti-timing: quando não há usuário/senha, ou o cliente foi removido
        // logicamente (ADR-038), ou anonimizado (LGPD — ADR-045: CanLogin=false),
        // executa um hash fictício de custo equivalente antes do 401 genérico
        // (mitiga enumeração por tempo e não revela o estado).
        if (customer is null || !customer.HasPassword || !customer.CanLogin)
        {
            _hasher.VerifyDummy(command.Password);
            throw new InvalidCredentialsException();
        }
        if (!_hasher.Verify(command.Password, customer.PasswordHash!)) throw new InvalidCredentialsException();

        // HOTFIX — confirmação de e-mail NÃO bloqueia mais o login. O acesso é
        // liberado para o usuário poder confirmar; o estado vai no DTO
        // (EmailConfirmed/PurchaseBlocked) e a restrição real é no checkout
        // (compra bloqueada quando não confirmado há mais de 30 dias).
        return AuthenticatedUserDto.From(customer, _clock.UtcNow);
    }
}
