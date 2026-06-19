using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.FeatureFlags;
using Store.Application.Settings.Dtos;

namespace Store.Application.Settings.Queries;

/// <summary>
/// Identidade pública da loja (nome, logo, banner da home, cores) para o
/// storefront. Não exige autenticação e não expõe contatos administrativos.
/// </summary>
public sealed record GetPublicStoreSettingsQuery : IQuery<PublicStoreSettingsDto>;

internal sealed class GetPublicStoreSettingsQueryHandler
    : IQueryHandler<GetPublicStoreSettingsQuery, PublicStoreSettingsDto>
{
    private readonly IStoreSettingsRepository _repository;
    private readonly IFeatureFlagService _featureFlags;

    public GetPublicStoreSettingsQueryHandler(
        IStoreSettingsRepository repository, IFeatureFlagService featureFlags)
    {
        _repository = repository;
        _featureFlags = featureFlags;
    }

    public async Task<PublicStoreSettingsDto> HandleAsync(GetPublicStoreSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await _repository.GetAsync(cancellationToken);
        var dto = StoreSettingsMapping.ToPublicDto(settings);

        // Bloco operacional (ADR-046): só flags públicas, para a UX da Store.
        var flags = await _featureFlags.GetPublicFlagsAsync(cancellationToken);
        bool Get(string key, bool fallback = true) => flags.TryGetValue(key, out var v) ? v : fallback;

        var operational = new PublicOperationalFlagsDto(
            PaymentsEnabled: Get(FeatureFlagKeys.Payments.Enabled),
            FastCheckoutEnabled: Get(FeatureFlagKeys.Payments.FastCheckoutEnabled),
            ShippingQuoteEnabled: Get(FeatureFlagKeys.Shipping.QuoteProviderEnabled),
            FallbackEstimatedQuoteEnabled: Get(FeatureFlagKeys.Shipping.FallbackEstimatedQuoteEnabled),
            CheckoutEnabled: Get(FeatureFlagKeys.Store.CheckoutEnabled),
            CartEnabled: Get(FeatureFlagKeys.Store.CartEnabled),
            MaintenanceMode: Get(FeatureFlagKeys.Store.MaintenanceModeEnabled, fallback: false));

        return dto with { Operational = operational };
    }
}
