using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Auditing;
using Store.Domain.Seo;

namespace Store.Application.Seo.Commands;

/// <summary>Cria ou atualiza (upsert) os metadados de SEO de uma página.</summary>
public sealed record UpsertSeoSettingCommand(
    string? PageKey,
    string? Title,
    string? Description,
    string? OgImageUrl) : ICommand<SeoSettingDto>;

internal sealed class UpsertSeoSettingCommandValidator : AbstractValidator<UpsertSeoSettingCommand>
{
    public UpsertSeoSettingCommandValidator()
    {
        RuleFor(x => x.PageKey)
            .Must(k => k is not null && SeoPages.All.Contains(k.Trim().ToLowerInvariant()))
            .WithMessage("Página de SEO inválida.");
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(320);
        RuleFor(x => x.OgImageUrl).MaximumLength(2048);
    }
}

internal sealed class UpsertSeoSettingCommandHandler : ICommandHandler<UpsertSeoSettingCommand, SeoSettingDto>
{
    private readonly ISeoSettingRepository _repository;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpsertSeoSettingCommand> _validator;

    public UpsertSeoSettingCommandHandler(
        ISeoSettingRepository repository,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UpsertSeoSettingCommand> validator)
    {
        _repository = repository;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<SeoSettingDto> HandleAsync(UpsertSeoSettingCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var key = SeoPages.Normalize(command.PageKey);
        var setting = await _repository.GetByPageKeyAsync(key, cancellationToken);
        if (setting is null)
        {
            setting = new SeoSetting(key, _clock.UtcNow);
            _repository.Add(setting);
        }

        setting.Update(command.Title, command.Description, command.OgImageUrl, _clock.UtcNow);

        await _audit.LogAsync(
            AdminAuditAction.SettingsUpdated,
            AuditedEntityType.SeoSetting,
            key,
            $"SEO: {key}",
            $"Metadados de SEO da página \"{key}\" atualizados.",
            after: new { command.Title, command.Description, command.OgImageUrl },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new SeoSettingDto(setting.PageKey, setting.Title, setting.Description, setting.OgImageUrl);
    }
}
