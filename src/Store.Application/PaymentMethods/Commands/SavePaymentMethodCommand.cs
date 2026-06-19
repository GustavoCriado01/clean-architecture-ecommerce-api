using FluentValidation;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Application.PaymentMethods.Commands;

/// <summary>
/// Salva um cartão para reuso futuro. O PAN e o CVV são usados apenas para
/// o registro no vault — saem de escopo imediatamente. O que persiste é
/// apenas alias + metadados (ADR-020).
/// </summary>
public sealed record SavePaymentMethodCommand(
    Guid CustomerId,
    string CardholderName,
    string CardNumber,
    int ExpirationMonth,
    int ExpirationYear,
    bool IsDefault) : ICommand<Guid>;

internal sealed class SavePaymentMethodCommandValidator : AbstractValidator<SavePaymentMethodCommand>
{
    public SavePaymentMethodCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.CardholderName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CardNumber)
            .NotEmpty()
            .Must(CardBrand.PassesLuhn)
            .WithMessage("Número do cartão inválido.");
        RuleFor(x => x.ExpirationMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.ExpirationYear).InclusiveBetween(DateTime.UtcNow.Year, DateTime.UtcNow.Year + 30);
    }
}

internal sealed class SavePaymentMethodCommandHandler : ICommandHandler<SavePaymentMethodCommand, Guid>
{
    private readonly ISavedPaymentMethodRepository _repo;
    private readonly IPaymentMethodVault _vault;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SavePaymentMethodCommand> _validator;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<SavePaymentMethodCommandHandler> _logger;

    public SavePaymentMethodCommandHandler(
        ISavedPaymentMethodRepository repo,
        IPaymentMethodVault vault,
        IUnitOfWork unitOfWork,
        IValidator<SavePaymentMethodCommand> validator,
        IDateTimeProvider clock,
        ILogger<SavePaymentMethodCommandHandler> logger)
    {
        _repo = repo;
        _vault = vault;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Guid> HandleAsync(SavePaymentMethodCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        // 1. Registra no vault. PAN é usado APENAS aqui e sai de escopo.
        var vaultResult = await _vault.RegisterCardAsync(
            new CardRegistration(
                command.CardNumber,
                command.CardholderName,
                command.ExpirationMonth,
                command.ExpirationYear),
            cancellationToken);

        // 2. Se IsDefault=true, desmarca os outros do mesmo cliente.
        if (command.IsDefault)
        {
            var existing = await _repo.ListByCustomerAsync(command.CustomerId, cancellationToken);
            foreach (var other in existing.Where(o => o.IsDefault))
            {
                other.UnmarkDefault(_clock.UtcNow);
                _repo.Update(other);
            }
        }

        // 3. Persiste APENAS alias + metadados. Nenhum PAN/CVV/Cryptography aqui.
        var saved = new SavedPaymentMethod(
            command.CustomerId,
            vaultResult.Brand,
            command.CardholderName,
            vaultResult.AliasToken,
            vaultResult.Last4Digits,
            command.ExpirationMonth,
            command.ExpirationYear,
            command.IsDefault,
            _clock.UtcNow);

        _repo.Add(saved);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "SavedPaymentMethod {Id} criado para customer {CustomerId} (brand={Brand}, last4={Last4})",
            saved.Id, saved.CustomerId, saved.Brand, saved.Last4Digits);

        return saved.Id;
    }
}
