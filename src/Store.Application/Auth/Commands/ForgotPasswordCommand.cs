using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Customers;

namespace Store.Application.Auth.Commands;

/// <summary>
/// BUGFIX SPRINT — recuperação de senha. Recebe um e-mail e, se existir um
/// cliente ativo com senha, gera um código de redefinição e envia por e-mail.
/// Mantém comportamento idempotente e silencioso quando o e-mail não existe ou
/// quando o cliente não tem senha — a resposta para o frontend é sempre
/// neutra, evitando enumeration de contas.
/// </summary>
public sealed record ForgotPasswordCommand(string Email) : ICommand;

internal sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

internal sealed class ForgotPasswordCommandHandler : ICommandHandler<ForgotPasswordCommand>
{
    public const string PasswordResetTemplateKey = "customer.account.password_reset";

    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ForgotPasswordCommand> _validator;
    private readonly IEmailDispatcher _email;
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;

    public ForgotPasswordCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<ForgotPasswordCommand> validator,
        IEmailDispatcher email,
        ILogger<ForgotPasswordCommandHandler> logger)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _email = email;
        _logger = logger;
    }

    public async Task HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByEmailAsync(command.Email, cancellationToken);
        if (customer is null)
        {
            _logger.LogInformation(
                "Forgot-password solicitado para e-mail inexistente: {Email}. Resposta neutra.",
                command.Email);
            return;
        }

        if (!customer.HasPassword)
        {
            _logger.LogInformation(
                "Forgot-password solicitado para cliente {CustomerId} sem senha (login via outro provedor?). Resposta neutra.",
                customer.Id);
            return;
        }

        var code = customer.RequestPasswordReset();
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["customerName"] = customer.Name,
                ["code"] = code,
            };
            await _email.EnqueueAsync(
                PasswordResetTemplateKey,
                customer.Email.Value,
                model,
                correlationId: customer.Id.ToString(),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Falha ao enviar e-mail de redefinição de senha para {Email}.",
                customer.Email.Value);
        }
    }
}
