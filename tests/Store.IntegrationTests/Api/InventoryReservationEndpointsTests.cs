using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Store.Application.Products.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class InventoryReservationEndpointsTests : IntegrationTestBase
{
    public InventoryReservationEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid cartId, Guid addressId)> SeedCartAsync(Guid productId, int quantity)
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity);
        return (customerId, cartId, addressId);
    }

    private async Task<ProductDto> GetProductAsync(Guid productId)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsAdmin();
        try
        {
            return (await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions))!;
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    [Fact]
    public async Task ProductDto_ExposesStockReservedAvailable()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);
        var (customerId, cartId, addressId) = await SeedCartAsync(productId, quantity: 3);
        await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        var dto = await GetProductAsync(productId);
        dto.Stock.Should().Be(10);             // físico inalterado na criação
        dto.ReservedStock.Should().Be(3);      // reserva ativa
        dto.AvailableStock.Should().Be(7);     // disponível = 10 - 3
    }

    [Fact]
    public async Task PaymentApproval_ConsumesReservation_DecrementsPhysical()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var (customerId, cartId, addressId) = await SeedCartAsync(productId, quantity: 2);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        var paymentId = await ReadIdAsync(payResp);
        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var dto = await GetProductAsync(productId);
        dto.Stock.Should().Be(3);          // físico caiu (5 - 2)
        dto.ReservedStock.Should().Be(0);  // reserva consumida
        dto.AvailableStock.Should().Be(3);
    }

    [Fact]
    public async Task PaymentRefusal_ReleasesReservation_RestoresAvailable()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var (customerId, cartId, addressId) = await SeedCartAsync(productId, quantity: 2);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        var paymentId = await ReadIdAsync(payResp);
        AsAdmin();
        (await Client.PostAsJsonAsync($"/api/payments/{paymentId}/simulate-refusal", new { Reason = "saldo" }))
            .EnsureSuccessStatusCode();

        var dto = await GetProductAsync(productId);
        dto.Stock.Should().Be(5);
        dto.ReservedStock.Should().Be(0);   // reserva liberada
        dto.AvailableStock.Should().Be(5);
    }

    [Fact]
    public async Task LastItem_TwoConcurrentOrders_OnlyOneSucceeds_NoOversell()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 1); // último item

        var a = await SeedCartAsync(productId, quantity: 1);
        var b = await SeedCartAsync(productId, quantity: 1);

        // Dispara os dois POST /api/orders em paralelo, cada um com seu token.
        var reqA = OrderRequest(a.customerId, a.cartId, a.addressId);
        var reqB = OrderRequest(b.customerId, b.cartId, b.addressId);
        var responses = await Task.WhenAll(Client.SendAsync(reqA), Client.SendAsync(reqB));

        var statuses = responses.Select(r => (int)r.StatusCode).ToArray();
        statuses.Count(s => s == 201).Should().Be(1);      // exatamente um cria
        statuses.Count(s => s is 400 or 409).Should().Be(1); // o outro recebe erro amigável

        var dto = await GetProductAsync(productId);
        dto.Stock.Should().Be(1);          // físico intacto (ninguém pagou)
        dto.ReservedStock.Should().Be(1);  // só uma reserva ativa
        dto.AvailableStock.Should().Be(0); // nunca negativo
    }

    [Fact]
    public async Task SecondCustomer_AfterReservation_GetsFriendlyOutOfStock()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 1);

        var first = await SeedCartAsync(productId, quantity: 1);
        await CreateOrderAsCustomerAsync(first.customerId, first.cartId, first.addressId); // reserva o item

        var second = await SeedCartAsync(productId, quantity: 1);
        AsCustomer(second.customerId);
        var response = await Client.PostAsJsonAsync("/api/orders",
            new { CartId = second.cartId, ShippingAddressId = second.addressId, CouponCode = (string?)null });

        ((int)response.StatusCode).Should().BeOneOf(400, 409);
        var body = await response.Content.ReadAsStringAsync();
        // ADR-044 — mensagem clara: "Estoque insuficiente ... Disponível: X, solicitado: Y."
        body.Should().Contain("Estoque insuficiente");
    }

    private static HttpRequestMessage OrderRequest(Guid customerId, Guid cartId, Guid addressId)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new { CartId = cartId, ShippingAddressId = addressId, CouponCode = (string?)null }),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AuthTokenHelper.CustomerToken(customerId));
        return req;
    }
}
