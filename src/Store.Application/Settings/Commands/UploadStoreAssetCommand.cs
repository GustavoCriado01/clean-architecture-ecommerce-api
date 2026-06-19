using FluentValidation;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Settings.Dtos;
using Store.Application.Settings.Queries;
using Store.Domain.Auditing;
using Store.Domain.Settings;

namespace Store.Application.Settings.Commands;

/// <summary>Asset visual da loja gerido por upload.</summary>
public enum StoreAssetType
{
    Logo,
    HomeHero,
}

/// <summary>
/// Faz upload de um asset visual da loja (logo ou banner da home) para o object
/// storage e grava a URL/storage key no <see cref="StoreSettings"/>. Usa key
/// fixa por asset (<c>store-assets/logo.webp</c> / <c>home-hero.webp</c>),
/// substituindo o arquivo anterior; a URL ganha <c>?v={ticks}</c> p/ cache bust.
/// </summary>
public sealed record UploadStoreAssetCommand(
    StoreAssetType Asset,
    Stream Content,
    string FileName,
    string ContentType) : ICommand<StoreSettingsDto>;

internal sealed class UploadStoreAssetCommandValidator : AbstractValidator<UploadStoreAssetCommand>
{
    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp",
    };

    public UploadStoreAssetCommandValidator(IOptions<StorageUploadOptions> options)
    {
        var maxBytes = options.Value.MaxUploadSizeBytes;

        RuleFor(x => x.Content).NotNull();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Tipo de imagem não suportado. Use JPEG, PNG ou WebP.");
        RuleFor(x => x.Content)
            .Must(stream => !stream.CanSeek || stream.Length > 0)
            .WithMessage("Arquivo vazio.");
        RuleFor(x => x.Content)
            .Must(stream => !stream.CanSeek || stream.Length <= maxBytes)
            .WithMessage($"Imagem excede o limite de {options.Value.MaxUploadSizeMb} MB.");
    }
}

internal sealed class UploadStoreAssetCommandHandler : ICommandHandler<UploadStoreAssetCommand, StoreSettingsDto>
{
    private readonly IStoreSettingsRepository _repository;
    private readonly IFileStorageProvider _storage;
    private readonly IImageProcessor _imageProcessor;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UploadStoreAssetCommand> _validator;

    public UploadStoreAssetCommandHandler(
        IStoreSettingsRepository repository,
        IFileStorageProvider storage,
        IImageProcessor imageProcessor,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UploadStoreAssetCommand> validator)
    {
        _repository = repository;
        _storage = storage;
        _imageProcessor = imageProcessor;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<StoreSettingsDto> HandleAsync(UploadStoreAssetCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var now = _clock.UtcNow;
        var storageKey = StorageKeys.StoreAsset(StoreAssets.Name(command.Asset));

        // Otimiza para WebP (usa só a versão "original"; o thumbnail é ignorado).
        using var processed = await _imageProcessor.ProcessAsync(command.Content, cancellationToken);
        var result = await _storage.UploadAsync(
            new FileStorageUpload(processed.Original, storageKey, processed.ContentType), cancellationToken);

        // Cache busting: a key é fixa, então versionamos a URL pública.
        var url = $"{result.PublicUrl}?v={now.Ticks}";

        var settings = await _repository.GetAsync(cancellationToken);
        if (settings is null)
        {
            settings = new StoreSettings(now);
            _repository.Add(settings);
        }

        if (command.Asset == StoreAssetType.Logo)
            settings.SetLogo(url, storageKey, now);
        else
            settings.SetHomeHero(url, storageKey, now);

        await _audit.LogAsync(
            AdminAuditAction.VisualIdentityUpdated,
            AuditedEntityType.StoreSettings,
            null,
            "Identidade da loja",
            $"Identidade visual atualizada: {(command.Asset == StoreAssetType.Logo ? "logo" : "banner da home")} enviado.",
            metadata: new { Asset = command.Asset.ToString() },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return StoreSettingsMapping.ToDto(settings);
    }
}

/// <summary>Mapeia o tipo de asset para o nome usado na storage key.</summary>
internal static class StoreAssets
{
    public static string Name(StoreAssetType asset) => asset switch
    {
        StoreAssetType.Logo => "logo",
        StoreAssetType.HomeHero => "home-hero",
        _ => throw new ArgumentOutOfRangeException(nameof(asset), asset, "Asset desconhecido."),
    };
}
