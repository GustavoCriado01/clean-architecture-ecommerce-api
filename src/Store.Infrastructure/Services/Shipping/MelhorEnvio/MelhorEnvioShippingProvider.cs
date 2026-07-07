using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Orders;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping.MelhorEnvio;

/// <summary>
/// Provider logístico Melhor Envio (ADR-054): implementa <see cref="IShippingProvider"/>.
/// Cria a etiqueta pelo fluxo carrinho → checkout → geração, re-cotando para obter o id
/// do serviço (casando com o nome contratado, senão o mais barato). Falha transitória é
/// exceção (a pipeline re-tenta); recusa definitiva volta como <c>Success=false</c>.
/// </summary>
internal sealed class MelhorEnvioShippingProvider : IShippingProvider
{
    private readonly MelhorEnvioClient _client;
    private readonly IMelhorEnvioAuthService _auth;
    private readonly IOrderRepository _orders;
    private readonly IOptionsMonitor<MelhorEnvioOptions> _options;
    private readonly ILogger<MelhorEnvioShippingProvider> _logger;

    public MelhorEnvioShippingProvider(
        MelhorEnvioClient client,
        IMelhorEnvioAuthService auth,
        IOrderRepository orders,
        IOptionsMonitor<MelhorEnvioOptions> options,
        ILogger<MelhorEnvioShippingProvider> logger)
    {
        _client = client;
        _auth = auth;
        _orders = orders;
        _options = options;
        _logger = logger;
    }

    public async Task<ShipmentCreationResult> CreateShipmentAsync(
        Guid orderId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orders.GetByIdAsync(orderId, cancellationToken);
            if (order is null)
                return new ShipmentCreationResult(false, null, null, "Pedido não encontrado.");

            var opt = _options.CurrentValue;
            if (string.IsNullOrWhiteSpace(opt.FromPostalCode) ||
                string.IsNullOrWhiteSpace(opt.Sender.Name) ||
                string.IsNullOrWhiteSpace(opt.Sender.Address) ||
                string.IsNullOrWhiteSpace(opt.Sender.PostalCode))
            {
                return new ShipmentCreationResult(false, null, null,
                    "Remetente do Melhor Envio não configurado (origem/nome/endereço).");
            }

            var token = await _auth.GetValidAccessTokenAsync(cancellationToken);
            var weight = PackageWeight(order, opt);

            var serviceId = await ResolveServiceIdAsync(order, opt, token, weight, cancellationToken);
            var cartId = await _client.AddToCartAsync(token, BuildCartPayload(order, opt, serviceId, weight), cancellationToken);
            await _client.CheckoutAsync(token, cartId, cancellationToken);
            var tracking = await _client.GenerateAsync(token, cartId, cancellationToken);

            _logger.LogInformation("Etiqueta Melhor Envio gerada para o pedido {OrderId} (cart {CartId}).", orderId, cartId);
            return new ShipmentCreationResult(true, cartId, tracking, null);
        }
        catch (TransientIntegrationException)
        {
            throw; // deixa a pipeline de resiliência re-tentar
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha definitiva ao criar etiqueta Melhor Envio para o pedido {OrderId}.", orderId);
            return new ShipmentCreationResult(false, null, null, ex.Message);
        }
    }

    public async Task<ShipmentCancelResult> CancelShipmentAsync(
        Guid orderId, string externalShipmentId, CancellationToken cancellationToken)
    {
        try
        {
            var token = await _auth.GetValidAccessTokenAsync(cancellationToken);
            await _client.CancelAsync(token, externalShipmentId, cancellationToken);
            return new ShipmentCancelResult(true, null);
        }
        catch (Exception ex)
        {
            return new ShipmentCancelResult(false, ex.Message);
        }
    }

    private async Task<int> ResolveServiceIdAsync(
        Order order, MelhorEnvioOptions opt, string token, decimal weight, CancellationToken cancellationToken)
    {
        var payload = new
        {
            from = new { postal_code = Digits(opt.FromPostalCode) },
            to = new { postal_code = Digits(order.ShippingAddress.ZipCode) },
            package = new { height = opt.PackageHeightCm, width = opt.PackageWidthCm, length = opt.PackageLengthCm, weight },
        };

        var quotes = await _client.CalculateAsync(token, payload, cancellationToken);
        var valid = quotes
            .Select(q => (q, price: ParsePrice(q.Price)))
            .Where(x => x.q.Error is null && x.price is > 0)
            .ToList();

        if (valid.Count == 0)
            throw new BusinessRuleException("Nenhuma opção de frete disponível para o pedido.", "melhor_envio_no_options");

        // Casa com o serviço contratado (nome no snapshot); senão, o mais barato.
        var contracted = order.ShippingSnapshot?.ServiceName;
        var match = valid.FirstOrDefault(x =>
            !string.IsNullOrWhiteSpace(contracted) &&
            ServiceName(x.q).Equals(contracted, StringComparison.OrdinalIgnoreCase));

        var chosen = match.q is not null ? match : valid.OrderBy(x => x.price).First();
        return chosen.q.Id;
    }

    private object BuildCartPayload(Order order, MelhorEnvioOptions opt, int serviceId, decimal weight)
    {
        var s = opt.Sender;
        var to = order.ShippingAddress;
        return new
        {
            service = serviceId,
            from = new
            {
                name = s.Name,
                phone = s.Phone,
                email = s.Email,
                document = Digits(s.Document),
                address = s.Address,
                number = s.Number,
                complement = s.Complement,
                district = s.District,
                city = s.City,
                state_abbr = s.StateAbbr,
                country_id = "BR",
                postal_code = Digits(s.PostalCode),
            },
            to = new
            {
                name = to.RecipientName,
                phone = to.RecipientPhone,
                document = Digits(to.RecipientDocument),
                address = to.Street,
                number = to.Number,
                complement = to.Complement,
                district = to.Neighborhood,
                city = to.City,
                state_abbr = to.State,
                country_id = to.Country.Equals("Brasil", StringComparison.OrdinalIgnoreCase) ? "BR" : to.Country,
                postal_code = Digits(to.ZipCode),
            },
            volumes = new[]
            {
                new { height = opt.PackageHeightCm, width = opt.PackageWidthCm, length = opt.PackageLengthCm, weight },
            },
            options = new
            {
                insurance_value = order.Subtotal.Amount,
                receipt = false,
                own_hand = false,
                reverse = false,
                non_commercial = true,
            },
        };
    }

    private static decimal PackageWeight(Order order, MelhorEnvioOptions opt)
    {
        var totalQuantity = Math.Max(order.Items.Sum(i => i.Quantity), 1);
        return Math.Max(opt.DefaultItemWeightKg * totalQuantity, 0.05m);
    }

    private static string ServiceName(MelhorEnvioQuoteOption option) =>
        string.Join(" ", new[] { option.Company?.Name, option.Name }.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static decimal? ParsePrice(string? price) =>
        decimal.TryParse(price, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string Digits(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : new string(value.Where(char.IsDigit).ToArray());
}
