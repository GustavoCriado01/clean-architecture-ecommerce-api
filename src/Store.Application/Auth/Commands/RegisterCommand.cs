using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Security;
using Store.Application.Abstractions.Services;
using Store.Application.Auth.Dtos;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Application.Auth.Commands;

public sealed record RegisterCommand(
    string Name,
    string Email,
    string? Phone,
    string Password,
    string ConfirmPassword,
    // LGPD (ADR-045): aceite obrigatório de Termos/Política; marketing opt-in opcional.
    bool AcceptedTerms = false,
    bool AcceptsMarketing = false)
    : ICommand<RegisterResultDto>;

internal sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    // Mesmo regex usado no frontend (storefront/lib/passwordPolicy.ts).
    // Falhar aqui mesmo se o frontend pular a validação.
    private const string StrongPassword =
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,128}$";

    public RegisterCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        // Telefone opcional: valida o formato apenas quando informado (opcional ≠ inválido).
        RuleFor(x => x.Phone)
            .Matches(@"^[1-9][0-9]9[0-9]{8}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Telefone inválido. Informe um celular com DDD: (00) 00000-0000.");
        RuleFor(x => x.Password).NotEmpty()
            .Matches(StrongPassword)
            .WithMessage("A senha deve ter pelo menos 8 caracteres, incluindo letra maiúscula, minúscula, número e caractere especial.");
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password)
            .WithMessage("As senhas não conferem.");
        // LGPD (ADR-045): criar conta exige aceitar Termos de Uso e Política de Privacidade.
        RuleFor(x => x.AcceptedTerms)
            .Equal(true)
            .WithMessage("É necessário aceitar os Termos de Uso e a Política de Privacidade.");
    }
}

internal sealed class RegisterCommandHandler : ICommandHandler<RegisterCommand, RegisterResultDto>
{
    public const string EmailConfirmationTemplateKey = "customer.account.email_confirmation";

    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RegisterCommand> _validator;
    private readonly IPasswordHasher _hasher;
    private readonly IEmailDispatcher _email;
    private readonly ILogger<RegisterCommandHandler> _logger;
    private readonly Store.Application.Common.PrivacyOptions _privacy;
    private readonly IDateTimeProvider _clock;

    public RegisterCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<RegisterCommand> validator,
        IPasswordHasher hasher,
        IEmailDispatcher email,
        ILogger<RegisterCommandHandler> logger,
        Microsoft.Extensions.Options.IOptions<Store.Application.Common.PrivacyOptions> privacy,
        IDateTimeProvider clock)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _hasher = hasher;
        _email = email;
        _logger = logger;
        _privacy = privacy.Value;
        _clock = clock;
    }

    public async Task<RegisterResultDto> HandleAsync(
        RegisterCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var email = new Email(command.Email);
        if (await _customers.ExistsByEmailAsync(email.Value, cancellationToken))
            throw new ValidationException($"Já existe cliente com o e-mail '{email.Value}'.");

        var customer = new Customer(command.Name, email, command.Phone);
        customer.SetPasswordHash(_hasher.Hash(command.Password));
        // LGPD (ADR-045): registra aceite de Termos/Política (versão atual) e o
        // consentimento de marketing (opt-in explícito — não pré-marcado no front).
        customer.RecordSignupConsents(
            _privacy.TermsVersion, _privacy.PrivacyPolicyVersion, command.AcceptsMarketing, _clock.UtcNow);
        var code = customer.GenerateEmailConfirmationCode();

        _customers.Add(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await TrySendCodeAsync(customer, code, cancellationToken);

        return new RegisterResultDto(customer.Id, customer.Email.Value, EmailConfirmationRequired: true);
    }

    private async Task TrySendCodeAsync(Customer customer, string code, CancellationToken ct)
    {
        try
        {
            var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["customerName"] = customer.Name,
                ["customerEmail"] = customer.Email.Value,
                ["code"] = code,
            };
            await _email.EnqueueAsync(EmailConfirmationTemplateKey, customer.Email.Value, model, correlationId: customer.Id.ToString(), ct);
        }
        catch (Exception ex)
        {
            // Mantém o registro válido mesmo se o e-mail falhar — o usuário
            // pode pedir reenvio via ResendConfirmationCodeCommand.
            _logger.LogError(
                ex,
                "Falha ao enviar código de confirmação para {Email} (customer {CustomerId}).",
                customer.Email.Value, customer.Id);
        }
    }
}
