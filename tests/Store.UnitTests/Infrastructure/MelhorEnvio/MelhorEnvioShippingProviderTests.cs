using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Infrastructure.MelhorEnvio;

/// <summary>
/// Provider Melhor Envio (ADR-054): fluxo carrinho→checkout→geração, guardas de config,
/// transitório re-lançado e cancelamento.
/// </summary>
public class MelhorEnvioShippingProviderTests
{
    private static readonly DateTime Now = new(2026, 7, 2, 12, 0, 0, DateTimeKind.Utc);

    private const string Quotes =
        """[{"id":7,"name":"PAC","price":"25.00","delivery_time":5,"company":{"name":"Correios"},"error":null}]""";

    private sealed class Monitor<T> : Microsoft.Extensions.Options.IOptionsMonitor<T> where T : class
    {
        public Monitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class RoutingHandler : HttpMessageHandler
    {
        private readonly Func<string, (HttpStatusCode status, string json)> _route;
        public RoutingHandler(Func<string, (HttpStatusCode, string)> route) => _route = route;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            var (status, json) = _route(path);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }

    private static MelhorEnvioOptions FullOptions() => new()
    {
        FromPostalCode = "01001000",
        Currency = "BRL",
        Sender = new MelhorEnvioSenderOptions
        {
            Name = "Loja Teste", Address = "Av. Central", Number = "1000",
            District = "Centro", City = "São Paulo", StateAbbr = "SP", PostalCode = "01001000",
            Document = "12345678000199", Phone = "11999999999", Email = "loja@teste.com",
        },
    };

    private static Order BuildOrder()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        customer.SetFiscalProfile("12345678900", CustomerType.Individual);
        var product = TestFactories.SampleProduct(name: "Mouse", sku: "M-1", price: 100m);

        return Order.Create(
            "ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 2) }, new Money(15m), now: Now, shippingServiceName: "Correios PAC");
    }

    private static MelhorEnvioShippingProvider Build(
        Func<string, (HttpStatusCode, string)> route, Order? order, MelhorEnvioOptions? options = null)
    {
        options ??= FullOptions();
        var http = new HttpClient(new RoutingHandler(route)) { BaseAddress = new Uri("https://sandbox.melhorenvio.com.br/") };
        var client = new MelhorEnvioClient(http, new Monitor<MelhorEnvioOptions>(options), NullLogger<MelhorEnvioClient>.Instance);

        var auth = Substitute.For<IMelhorEnvioAuthService>();
        auth.GetValidAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("TOKEN");

        var orders = Substitute.For<IOrderRepository>();
        orders.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(order);

        return new MelhorEnvioShippingProvider(client, auth, orders,
            new Monitor<MelhorEnvioOptions>(options), NullLogger<MelhorEnvioShippingProvider>.Instance);
    }

    private static (HttpStatusCode, string) DefaultRoute(string path) => path switch
    {
        _ when path.EndsWith("/shipment/calculate") => (HttpStatusCode.OK, Quotes),
        _ when path.EndsWith("/me/cart") => (HttpStatusCode.OK, """{"id":"CART-1"}"""),
        _ when path.EndsWith("/shipment/checkout") => (HttpStatusCode.OK, "{}"),
        _ when path.EndsWith("/shipment/generate") => (HttpStatusCode.OK, """{"CART-1":{"tracking":"BR123XYZ"}}"""),
        _ when path.EndsWith("/shipment/cancel") => (HttpStatusCode.OK, "{}"),
        _ => (HttpStatusCode.OK, "{}"),
    };

    [Fact]
    public async Task Create_HappyPath_ReturnsCartIdAndTracking()
    {
        var provider = Build(DefaultRoute, BuildOrder());

        var result = await provider.CreateShipmentAsync(Guid.NewGuid(), "idem", CancellationToken.None);

        result.Success.Should().BeTrue();
        result.ExternalShipmentId.Should().Be("CART-1");
        result.TrackingCode.Should().Be("BR123XYZ");
    }

    [Fact]
    public async Task Create_OrderNotFound_ReturnsFailure()
    {
        var provider = Build(DefaultRoute, order: null);

        var result = await provider.CreateShipmentAsync(Guid.NewGuid(), null, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("não encontrado");
    }

    [Fact]
    public async Task Create_MissingSender_ReturnsFailure()
    {
        var opts = FullOptions();
        opts.Sender.Name = ""; // remetente incompleto
        var provider = Build(DefaultRoute, BuildOrder(), opts);

        var result = await provider.CreateShipmentAsync(Guid.NewGuid(), null, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("Remetente");
    }

    [Fact]
    public async Task Create_TransientOnCart_Propagates()
    {
        (HttpStatusCode, string) Route(string path) =>
            path.EndsWith("/me/cart") ? (HttpStatusCode.ServiceUnavailable, "{}") : DefaultRoute(path);
        var provider = Build(Route, BuildOrder());

        var act = () => provider.CreateShipmentAsync(Guid.NewGuid(), null, CancellationToken.None);

        await act.Should().ThrowAsync<TransientIntegrationException>();
    }

    [Fact]
    public async Task Cancel_Success_ReturnsSuccess()
    {
        var provider = Build(DefaultRoute, BuildOrder());

        var result = await provider.CancelShipmentAsync(Guid.NewGuid(), "CART-1", CancellationToken.None);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task Cancel_Rejected_ReturnsFailure()
    {
        (HttpStatusCode, string) Route(string path) =>
            path.EndsWith("/shipment/cancel") ? (HttpStatusCode.UnprocessableEntity, "{}") : DefaultRoute(path);
        var provider = Build(Route, BuildOrder());

        var result = await provider.CancelShipmentAsync(Guid.NewGuid(), "CART-1", CancellationToken.None);

        result.Success.Should().BeFalse();
    }
}
