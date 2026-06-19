using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;

namespace Store.Application.Auth.Commands;

public sealed record ResendConfirmationCodeCommand(string Email) : ICommand;

internal sealed class ResendConfirmationCodeCommandValidator
    : AbstractValidator<ResendConfirmationCodeCommand>
{
    public ResendConfirmationCodeCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

internal sealed class ResendConfirmationCodeCommandHandler
    : ICommandHandler<ResendConfirmationCodeCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ResendConfirmationCodeCommand> _validator;
    private readonly IEmailDispatcher _email;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<ResendConfirmationCodeCommandHandler> _logger;

    public ResendConfirmationCodeCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<ResendConfirmationCodeCommand> validator,
        IEmailDispatcher email,
        IDateTimeProvider clock,
        ILogger<ResendConfirmationCodeCommandHandler> logger)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _email = email;
        _clock = clock;
        _logger = logger;
    }

    public async Task HandleAsync(
        ResendConfirmationCodeCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // Intentionally idempotent and silent: if the e-mail doesn't exist or
        // the customer is already confirmed, we return 204 anyway to avoid
        // leaking which addresses are registered.
        var customer = await _customers.GetByEmailAsync(command.Email, cancellationToken);
        if (customer is null || customer.IsEmailConfirmed) return;

        // Cooldown: 1 reenvio a cada 2 minutos.
        var now = _clock.UtcNow;
        if (!customer.CanResendConfirmationCode(now))
            throw new EmailConfirmationCooldownException(customer.EmailConfirmationResendAvailableAt!.Value - now);

        var code = customer.GenerateEmailConfirmationCode(now);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["customerName"] = customer.Name,
                ["customerEmail"] = customer.Email.Value,
                ["code"] = code,
            };
            await _email.EnqueueAsync(
                RegisterCommandHandler.EmailConfirmationTemplateKey,
                customer.Email.Value,
                model,
                correlationId: customer.Id.ToString(),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Falha ao reenviar código de confirmação para {Email}.",
                customer.Email.Value);
        }
    }
}
