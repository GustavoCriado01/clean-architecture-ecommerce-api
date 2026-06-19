using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Orders.Dtos;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Idempotência de checkout/pagamento (ADR-040): mesma Idempotency-Key não cria
/// pedido/pagamento duplicado; payload diferente com a mesma key → 409; concorrência
/// não duplica pedido (índice único arbitra).
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class IdempotencyEndpointsTests : IntegrationTestBase
{
    public IdempotencyEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid CustomerId, Guid CartId, Guid AddressId)> ArrangeCheckoutAsync()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 50);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, 1);
        return (customerId, cartId, addressId);
    }

    private async Task<HttpResponseMessage> PostOrderAsync(
        Guid customerId, Guid cartId, Guid addressId, string? idempotencyKey, string? couponCode = null)
    {
        AsCustomer(customerId);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new { CartId = cartId, ShippingAddressId = addressId, CouponCode = couponCode }),
        };
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await Client.SendAsync(request);
    }

    private async Task<int> CountOrdersAsync(Guid customerId)
    {
        AsCustomer(customerId);
        var list = await Client.GetFromJsonAsync<PagedResponse<OrderSummaryDto>>(
            $"/api/customers/{customerId}/orders?page=1&pageSize=50", JsonOptions);
        return list!.Data.Count;
    }

    [Fact]
    public async Task Checkout_SameIdempotencyKey_ReturnsSameOrder_NoDuplicate()
    {
        var (customerId, cartId, addressId) = await ArrangeCheckoutAsync();
        var key = $"idem-{Guid.NewGuid():N}";

        var first = await PostOrderAsync(customerId, cartId, addressId, key);
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstId = await ReadIdAsync(first);

        // Repetição com a MESMA key: retorna o mesmo pedido (carrinho já foi esvaziado,
        // mas a idempotência responde com o pedido existente — não "carrinho vazio").
        var second = await PostOrderAsync(customerId, cartId, addressId, key);
        second.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondId = await ReadIdAsync(second);

        secondId.Should().Be(firstId);
        (await CountOrdersAsync(customerId)).Should().Be(1);
    }

    [Fact]
    public async Task Checkout_SameKey_DifferentPayload_Returns409()
    {
        var (customerId, cartId, addressId) = await ArrangeCheckoutAsync();
        var key = $"idem-{Guid.NewGuid():N}";

        var first = await PostOrderAsync(customerId, cartId, addressId, key);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        // Mesma key, payload diferente (cupom adicionado) → conflito.
        var conflict = await PostOrderAsync(customerId, cartId, addressId, key, couponCode: "ANYCOUPON");
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Checkout_ConcurrentSameKey_DoesNotDuplicateOrder()
    {
        var (customerId, cartId, addressId) = await ArrangeCheckoutAsync();
        var key = $"idem-{Guid.NewGuid():N}";

        var t1 = PostOrderAsync(customerId, cartId, addressId, key);
        var t2 = PostOrderAsync(customerId, cartId, addressId, key);
        var responses = await Task.WhenAll(t1, t2);

        // Pelo menos uma cria (201); a outra é 201 (replay do mesmo pedido) ou 409.
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.Created);
        foreach (var r in responses)
            r.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.Conflict);

        // Independentemente da corrida, só UM pedido foi criado.
        (await CountOrdersAsync(customerId)).Should().Be(1);
    }

    [Fact]
    public async Task CreatePayment_TwiceForSameOrder_ReturnsSamePayment()
    {
        var (customerId, cartId, addressId) = await ArrangeCheckoutAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var first = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "Pix" });
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstPaymentId = await ReadIdAsync(first);

        // Segundo create para o MESMO pedido: retorna o pagamento ativo existente.
        var second = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "Pix" });
        second.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondPaymentId = await ReadIdAsync(second);

        secondPaymentId.Should().Be(firstPaymentId);
    }
}
