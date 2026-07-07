using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;
using Store.Infrastructure.Services.Shipping;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;

namespace Store.UnitTests.Infrastructure.MelhorEnvio;

/// <summary>
/// Cotação Melhor Envio (ADR-054): mapeia/escolhe a opção mais barata e o selector
/// alterna provider externo × interno pela flag.
/// </summary>
public class MelhorEnvioShippingTests
{
    private static readonly Address Destination =
        new("Rua A", "100", null, "Centro", "São Paulo", "SP", "20040-030", "Brasil");

    private static readonly IReadOnlyCollection<ShippingItem> Items =
        new[] { new ShippingItem(Guid.NewGuid(), 2) };

    private const string QuotesJson = """
        [
          {"id":1,"name":"PAC","price":"25.00","delivery_time":5,"company":{"name":"Correios"},"error":null},
          {"id":2,"name":"SEDEX","price":"40.00","delivery_time":2,"company":{"name":"Correios"},"error":null},
          {"id":3,"name":"Package","price":null,"delivery_time":null,"company":{"name":"Jadlog"},"error":"CEP fora de área"}
        ]
        """;

    private sealed class Monitor<T> : Microsoft.Extensions.Options.IOptionsMonitor<T> where T : class
    {
        public Monitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _json;
        public string? LastAuthorization { get; private set; }
        public StubHandler(string json) => _json = json;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json"),
            });
        }
    }

    private static MelhorEnvioShippingService BuildService(
        out StubHandler handler, MelhorEnvioOptions? options = null, string json = QuotesJson)
    {
        options ??= new MelhorEnvioOptions { FromPostalCode = "01001000", Currency = "BRL" };
        handler = new StubHandler(json);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.melhorenvio.com.br/") };
        var client = new MelhorEnvioClient(http, new Monitor<MelhorEnvioOptions>(options),
            NullLogger<MelhorEnvioClient>.Instance);

        var auth = Substitute.For<IMelhorEnvioAuthService>();
        auth.GetValidAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("TOKEN-123");

        return new MelhorEnvioShippingService(client, auth,
            new Monitor<MelhorEnvioOptions>(options), NullLogger<MelhorEnvioShippingService>.Instance);
    }

    [Fact]
    public async Task Calculate_PicksCheapestValidOption_AndMapsFields()
    {
        var svc = BuildService(out var handler);

        var result = await svc.CalculateAsync(Destination, Items, CancellationToken.None);

        result.Cost.Amount.Should().Be(25.00m);
        result.Cost.Currency.Should().Be("BRL");
        result.EstimatedDeliveryDays.Should().Be(5);
        result.Source.Should().Be(ShippingQuoteSource.ProviderQuote);
        result.ServiceName.Should().Be("Correios PAC");
        handler.LastAuthorization.Should().Be("Bearer TOKEN-123");
    }

    [Fact]
    public async Task Calculate_AllOptionsWithError_ThrowsNoOptions()
    {
        const string json = """[{"id":3,"name":"X","price":null,"delivery_time":null,"company":{"name":"J"},"error":"indisponível"}]""";
        var svc = BuildService(out _, json: json);

        var act = () => svc.CalculateAsync(Destination, Items, CancellationToken.None);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be("melhor_envio_no_options");
    }

    [Fact]
    public async Task Calculate_MissingOriginPostalCode_Throws()
    {
        var svc = BuildService(out _, new MelhorEnvioOptions { FromPostalCode = "", Currency = "BRL" });

        var act = () => svc.CalculateAsync(Destination, Items, CancellationToken.None);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be("melhor_envio_origin_missing");
    }

    // ---------- Selector ----------

    private static ShippingServiceSelector BuildSelector(bool flagEnabled, out StubHandler handler)
    {
        var melhorEnvio = BuildService(out handler);
        var configurable = new ConfigurableShippingService(new Monitor<ShippingOptions>(
            new ShippingOptions { BaseCost = 15, PerItemCost = 5, FreeAboveQuantity = 100, Currency = "BRL", EstimatedDays = 7 }));

        var flags = Substitute.For<IFeatureFlagService>();
        flags.IsEnabledAsync(FeatureFlagKeys.Shipping.MelhorEnvioEnabled, Arg.Any<CancellationToken>()).Returns(flagEnabled);

        return new ShippingServiceSelector(flags, melhorEnvio, configurable,
            NullLogger<ShippingServiceSelector>.Instance);
    }

    [Fact]
    public async Task Selector_FlagOn_UsesMelhorEnvio()
    {
        var selector = BuildSelector(flagEnabled: true, out var handler);

        var result = await selector.CalculateAsync(Destination, Items, CancellationToken.None);

        result.ServiceName.Should().Be("Correios PAC"); // veio do Melhor Envio
        handler.LastAuthorization.Should().Be("Bearer TOKEN-123");
    }

    [Fact]
    public async Task Selector_FlagOff_UsesInternalCalculation()
    {
        var selector = BuildSelector(flagEnabled: false, out var handler);

        var result = await selector.CalculateAsync(Destination, Items, CancellationToken.None);

        // Cálculo interno: BaseCost 15 + PerItem 5 × 2 = 25, sem nome de serviço.
        result.ServiceName.Should().BeNull();
        result.Cost.Amount.Should().Be(25m);
        handler.LastAuthorization.Should().BeNull(); // Melhor Envio não foi chamado
    }
}
