using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Settings.Dtos;
using Store.Domain.Settings;

namespace Store.Application.Settings.Queries;

/// <summary>Devolve a configuração white-label atual (ou tudo nulo se inexistente).</summary>
public sealed record GetStoreSettingsQuery : IQuery<StoreSettingsDto>;

internal sealed class GetStoreSettingsQueryHandler : IQueryHandler<GetStoreSettingsQuery, StoreSettingsDto>
{
    private readonly IStoreSettingsRepository _repository;

    public GetStoreSettingsQueryHandler(IStoreSettingsRepository repository)
    {
        _repository = repository;
    }

    public async Task<StoreSettingsDto> HandleAsync(GetStoreSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await _repository.GetAsync(cancellationToken);
        return StoreSettingsMapping.ToDto(settings);
    }
}

/// <summary>Mapeamento compartilhado entre os handlers de settings.</summary>
internal static class StoreSettingsMapping
{
    public static StoreSettingsDto ToDto(StoreSettings? s) => new(
        s?.StoreName,
        s?.LogoUrl,
        s?.HomeHeroImageUrl,
        s?.PrimaryColor,
        s?.SecondaryColor,
        s?.SupportEmail,
        s?.SupportPhone,
        s?.WebsiteUrl,
        ToStorefront(s));

    public static PublicStoreSettingsDto ToPublicDto(StoreSettings? s) => new(
        s?.StoreName,
        s?.LogoUrl,
        s?.HomeHeroImageUrl,
        s?.PrimaryColor,
        s?.SecondaryColor,
        ToStorefront(s));

    /// <summary>Conteúdo da vitrine — usa os defaults da entidade quando não há linha.</summary>
    private static StorefrontContentDto ToStorefront(StoreSettings? s) => new(
        AnnouncementEnabled: s?.AnnouncementEnabled ?? true,
        AnnouncementText: s?.AnnouncementText,
        MaxInterestFreeInstallments: s?.MaxInterestFreeInstallments ?? 10,
        ShowPixPrice: s?.ShowPixPrice ?? true,
        PixDiscountPercent: s?.PixDiscountPercent ?? 5);
}
