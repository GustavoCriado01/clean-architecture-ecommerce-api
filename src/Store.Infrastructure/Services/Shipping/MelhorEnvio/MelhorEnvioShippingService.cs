using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping.MelhorEnvio;

/// <summary>
/// Cotação de frete via Melhor Envio (ADR-054): implementa <see cref="IShippingService"/>.
/// Monta um pacote único (dimensões padrão; peso = peso/item × quantidade), cota via
/// <c>/api/v2/me/shipment/calculate</c> e escolhe a opção válida mais barata. Fica por
/// dentro do <c>ResilientShippingService</c> (timeout 3s + fallback estimado).
/// </summary>
internal sealed class MelhorEnvioShippingService : IShippingService
{
    private readonly MelhorEnvioClient _client;
    private readonly IMelhorEnvioAuthService _auth;
    private readonly IOptionsMonitor<MelhorEnvioOptions> _options;
    private readonly ILogger<MelhorEnvioShippingService> _logger;

    public MelhorEnvioShippingService(
        MelhorEnvioClient client,
        IMelhorEnvioAuthService auth,
        IOptionsMonitor<MelhorEnvioOptions> options,
        ILogger<MelhorEnvioShippingService> logger)
    {
        _client = client;
        _auth = auth;
        _options = options;
        _logger = logger;
    }

    public async Task<ShippingCalculation> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;

        if (string.IsNullOrWhiteSpace(opt.FromPostalCode))
            throw new BusinessRuleException(
                "CEP de origem da loja não configurado para o Melhor Envio.", "melhor_envio_origin_missing");

        var token = await _auth.GetValidAccessTokenAsync(cancellationToken);

        var totalQuantity = Math.Max(items.Sum(i => i.Quantity), 1);
        var weight = Math.Max(opt.DefaultItemWeightKg * totalQuantity, 0.05m);

        var payload = new
        {
            from = new { postal_code = Digits(opt.FromPostalCode) },
            to = new { postal_code = Digits(destination.ZipCode) },
            package = new
            {
                height = opt.PackageHeightCm,
                width = opt.PackageWidthCm,
                length = opt.PackageLengthCm,
                weight,
            },
        };

        var quotes = await _client.CalculateAsync(token, payload, cancellationToken);

        var best = quotes
            .Select(q => (q, price: ParsePrice(q)))
            .Where(x => x.q.Error is null && x.price is > 0)
            .OrderBy(x => x.price)
            .Select(x => (x.q, price: x.price!.Value))
            .FirstOrDefault();

        if (best.q is null)
        {
            _logger.LogWarning("Melhor Envio não retornou opção de frete válida para {Cep}.", destination.ZipCode);
            throw new BusinessRuleException(
                "Nenhuma opção de frete disponível para o endereço informado.", "melhor_envio_no_options");
        }

        var serviceName = string.Join(" ", new[] { best.q.Company?.Name, best.q.Name }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

        return new ShippingCalculation(
            new Money(best.price, opt.Currency),
            best.q.DeliveryTime,
            ShippingQuoteSource.ProviderQuote,
            string.IsNullOrWhiteSpace(serviceName) ? null : serviceName);
    }

    private static decimal? ParsePrice(MelhorEnvioQuoteOption option) =>
        decimal.TryParse(option.Price, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    private static string Digits(string value) =>
        new(value.Where(char.IsDigit).ToArray());
}
