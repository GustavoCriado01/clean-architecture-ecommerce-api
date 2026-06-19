using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping;

/// <summary>
/// Decorator de resiliência (ADR-039) sobre o cálculo de frete. Aplica a pipeline
/// "shipping-quote" (timeout total de 3s + retry curto + circuit breaker) e, se o
/// provider falhar/estourar timeout/abrir o circuito, retorna um FALLBACK ESTIMADO
/// (quando habilitado), marcado como <see cref="ShippingQuoteSource.Estimated"/>.
/// Se o fallback estiver desabilitado, propaga o erro para a UI tratar.
/// </summary>
internal sealed class ResilientShippingService : IShippingService
{
    private readonly IShippingService _inner;
    private readonly IResilienceExecutor _resilience;
    private readonly IOptionsMonitor<ExternalIntegrationsOptions> _integration;
    private readonly IOptionsMonitor<ShippingOptions> _shipping;
    private readonly IFeatureFlagService _featureFlags;
    private readonly ILogger<ResilientShippingService> _logger;

    public ResilientShippingService(
        IShippingService inner,
        IResilienceExecutor resilience,
        IOptionsMonitor<ExternalIntegrationsOptions> integration,
        IOptionsMonitor<ShippingOptions> shipping,
        IFeatureFlagService featureFlags,
        ILogger<ResilientShippingService> logger)
    {
        _inner = inner;
        _resilience = resilience;
        _integration = integration;
        _shipping = shipping;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    public async Task<ShippingCalculation> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken)
    {
        var fallback = _integration.CurrentValue.ShippingQuote.Fallback;

        // KILL SWITCH (ADR-046): se a cotação via provider estiver desligada por
        // configuração operacional, NÃO chamamos o provider (evita falsa falha / circuito).
        // Usa o fallback estimado quando permitido; senão, bloqueia a cotação com mensagem clara.
        var providerEnabled = await _featureFlags.IsEnabledAsync(
            FeatureFlagKeys.Shipping.QuoteProviderEnabled, cancellationToken);
        if (!providerEnabled)
        {
            var fallbackAllowed = await _featureFlags.IsEnabledAsync(
                FeatureFlagKeys.Shipping.FallbackEstimatedQuoteEnabled, cancellationToken);
            if (fallbackAllowed && fallback.Enabled)
            {
                _logger.LogInformation("Cotação de frete desligada por flag — usando fallback estimado.");
                return EstimatedQuote(fallback);
            }
            throw new FeatureDisabledException(
                FeatureFlagKeys.Shipping.QuoteProviderEnabled,
                "A cotação de frete está temporariamente indisponível. Tente novamente mais tarde.");
        }

        try
        {
            return await _resilience.ExecuteAsync(
                ResiliencePipelines.ShippingQuote,
                "shipping-quote",
                token => _inner.CalculateAsync(destination, items, token),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancelamento real do cliente — não mascarar com fallback.
            throw;
        }
        catch (Exception ex)
        {
            // Fallback respeita tanto o appsettings quanto a flag operacional (ADR-046).
            var fallbackAllowed = fallback.Enabled && await _featureFlags.IsEnabledAsync(
                FeatureFlagKeys.Shipping.FallbackEstimatedQuoteEnabled, cancellationToken);
            if (!fallbackAllowed)
            {
                _logger.LogWarning(ex,
                    "Cotação de frete falhou e o fallback está desabilitado — propagando erro.");
                throw;
            }

            _logger.LogWarning(ex,
                "Cotação de frete indisponível — aplicando fallback estimado ({Cost}).",
                fallback.EstimatedCost);

            return EstimatedQuote(fallback);
        }
    }

    private ShippingCalculation EstimatedQuote(ShippingFallbackOptions fallback)
    {
        var currency = _shipping.CurrentValue.Currency;
        return new ShippingCalculation(
            new Money(fallback.EstimatedCost, currency),
            fallback.EstimatedDeliveryDays,
            ShippingQuoteSource.Estimated,
            fallback.ServiceName,
            fallback.Message);
    }
}
