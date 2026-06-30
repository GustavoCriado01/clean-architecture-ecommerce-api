using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Settings.Dtos;
using Store.Application.Settings.Queries;
using Store.Domain.Auditing;
using Store.Domain.Settings;

namespace Store.Application.Settings.Commands;

/// <summary>
/// Atualiza (upsert) os campos textuais da identidade white-label da loja.
/// Logo e banner da home NÃO são geridos aqui — têm endpoints de upload
/// próprios. Todos os campos são opcionais; vazios voltam ao default neutro.
/// </summary>
public sealed record UpdateStoreSettingsCommand(
    string? StoreName,
    string? PrimaryColor,
    string? SecondaryColor,
    string? SupportEmail,
    string? SupportPhone,
    string? WebsiteUrl,
    // Conteúdo da vitrine (faixa de aviso + parcelamento/Pix). Defaults sensatos
    // quando o request antigo (sem esses campos) é desserializado.
    bool AnnouncementEnabled = true,
    string? AnnouncementText = null,
    int MaxInterestFreeInstallments = 10,
    bool ShowPixPrice = true,
    int PixDiscountPercent = 5) : ICommand<StoreSettingsDto>;

internal sealed class UpdateStoreSettingsCommandValidator : AbstractValidator<UpdateStoreSettingsCommand>
{
    public UpdateStoreSettingsCommandValidator()
    {
        RuleFor(x => x.StoreName).MaximumLength(150);
        RuleFor(x => x.SupportPhone).MaximumLength(50);
        RuleFor(x => x.SupportEmail).MaximumLength(200)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.SupportEmail));

        RuleFor(x => x.PrimaryColor).Must(BeHexColor)
            .When(x => !string.IsNullOrWhiteSpace(x.PrimaryColor))
            .WithMessage("PrimaryColor deve ser hex (#rgb ou #rrggbb).");
        RuleFor(x => x.SecondaryColor).Must(BeHexColor)
            .When(x => !string.IsNullOrWhiteSpace(x.SecondaryColor))
            .WithMessage("SecondaryColor deve ser hex (#rgb ou #rrggbb).");

        RuleFor(x => x.WebsiteUrl).Must(BeHttpUrl)
            .When(x => !string.IsNullOrWhiteSpace(x.WebsiteUrl))
            .WithMessage("WebsiteUrl deve começar com http:// ou https://.");

        RuleFor(x => x.AnnouncementText).MaximumLength(200);
        RuleFor(x => x.MaxInterestFreeInstallments).InclusiveBetween(1, 12);
        RuleFor(x => x.PixDiscountPercent).InclusiveBetween(0, 100);
    }

    private static bool BeHexColor(string? value) =>
        System.Text.RegularExpressions.Regex.IsMatch(value!.Trim(), "^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$");

    private static bool BeHttpUrl(string? value) =>
        value!.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

internal sealed class UpdateStoreSettingsCommandHandler : ICommandHandler<UpdateStoreSettingsCommand, StoreSettingsDto>
{
    private readonly IStoreSettingsRepository _repository;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpdateStoreSettingsCommand> _validator;

    public UpdateStoreSettingsCommandHandler(
        IStoreSettingsRepository repository,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UpdateStoreSettingsCommand> validator)
    {
        _repository = repository;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<StoreSettingsDto> HandleAsync(UpdateStoreSettingsCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var settings = await _repository.GetAsync(cancellationToken);
        if (settings is null)
        {
            settings = new StoreSettings(_clock.UtcNow);
            _repository.Add(settings);
        }

        settings.Update(
            command.StoreName,
            command.PrimaryColor,
            command.SecondaryColor,
            command.SupportEmail,
            command.SupportPhone,
            command.WebsiteUrl,
            _clock.UtcNow);

        settings.ConfigureStorefront(
            command.AnnouncementEnabled,
            command.AnnouncementText,
            command.MaxInterestFreeInstallments,
            command.ShowPixPrice,
            command.PixDiscountPercent,
            _clock.UtcNow);

        await _audit.LogAsync(
            AdminAuditAction.SettingsUpdated,
            AuditedEntityType.StoreSettings,
            null,
            "Identidade da loja",
            "Configurações da loja (identidade visual) atualizadas.",
            after: new
            {
                command.StoreName,
                command.PrimaryColor,
                command.SecondaryColor,
                command.SupportEmail,
                command.SupportPhone,
                command.WebsiteUrl,
                command.AnnouncementEnabled,
                command.AnnouncementText,
                command.MaxInterestFreeInstallments,
                command.ShowPixPrice,
                command.PixDiscountPercent,
            },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return StoreSettingsMapping.ToDto(settings);
    }
}
