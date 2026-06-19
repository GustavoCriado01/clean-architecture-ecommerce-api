using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Settings.Dtos;
using Store.Application.Settings.Queries;
using Store.Domain.Auditing;

namespace Store.Application.Settings.Commands;

/// <summary>
/// Remove um asset visual da loja (logo ou banner da home): apaga o objeto do
/// storage (best-effort) e limpa a URL/storage key no <see cref="Store.Domain.Settings.StoreSettings"/>.
/// Idempotente: se não houver asset, apenas devolve o estado atual.
/// </summary>
public sealed record RemoveStoreAssetCommand(StoreAssetType Asset) : ICommand<StoreSettingsDto>;

internal sealed class RemoveStoreAssetCommandHandler : ICommandHandler<RemoveStoreAssetCommand, StoreSettingsDto>
{
    private readonly IStoreSettingsRepository _repository;
    private readonly IFileStorageProvider _storage;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public RemoveStoreAssetCommandHandler(
        IStoreSettingsRepository repository,
        IFileStorageProvider storage,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _repository = repository;
        _storage = storage;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<StoreSettingsDto> HandleAsync(RemoveStoreAssetCommand command, CancellationToken cancellationToken)
    {
        var settings = await _repository.GetAsync(cancellationToken);
        if (settings is null)
            return StoreSettingsMapping.ToDto(null);

        var storageKey = command.Asset == StoreAssetType.Logo
            ? settings.LogoStorageKey
            : settings.HomeHeroStorageKey;

        if (!string.IsNullOrWhiteSpace(storageKey))
            await _storage.DeleteAsync(storageKey, cancellationToken);

        if (command.Asset == StoreAssetType.Logo)
            settings.ClearLogo(_clock.UtcNow);
        else
            settings.ClearHomeHero(_clock.UtcNow);

        await _audit.LogAsync(
            AdminAuditAction.VisualIdentityUpdated,
            AuditedEntityType.StoreSettings,
            null,
            "Identidade da loja",
            $"Identidade visual atualizada: {(command.Asset == StoreAssetType.Logo ? "logo" : "banner da home")} removido.",
            metadata: new { Asset = command.Asset.ToString() },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return StoreSettingsMapping.ToDto(settings);
    }
}
