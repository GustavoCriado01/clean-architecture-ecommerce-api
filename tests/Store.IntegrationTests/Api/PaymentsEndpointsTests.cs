using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Orders.Dtos;
using Store.Application.Payments.Dtos;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class PaymentsEndpointsTests : IntegrationTestBase
{
    public PaymentsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid orderId)> SeedOrderAsync(decimal unitPrice = 200m, int quantity = 1)
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: unitPrice, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);
        return (customerId, orderId);
    }

    [Fact]
    public async Task PostPayment_Owner_Creates()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        // Pix não passa pelo vault → fica Pending até simulate-approval.
        var response = await Client.PostAsJsonAsync("/api/payments", new
        {
            OrderId = orderId,
            Method = "Pix",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var paymentId = await ReadIdAsync(response);

        var dto = await Client.GetFromJsonAsync<PaymentDto>($"/api/payments/{paymentId}", JsonOptions);
        dto!.OrderId.Should().Be(orderId);
        dto.Status.Should().Be(PaymentStatus.Pending);
        dto.Amount.Amount.Should().BeGreaterThan(0m);

        // ordem transita para AwaitingPayment ao criar payment
        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        order!.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task PostPayment_CreditCard_WithCardData_GoesThroughVault_StatusReflectsResult()
    {
        // Phase 14 / ADR-020: CreditCard com CardData chama vault → status Approved
        // (mode default AlwaysApprove). PAN/CVV não persistem em lugar nenhum.
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/payments", new
        {
            OrderId = orderId,
            Method = "CreditCard",
            Cvv = "123",
            CardData = new
            {
                CardholderName = "Cliente Teste",
                CardNumber = "4111111111111111",
                ExpirationMonth = 12,
                ExpirationYear = 2030,
            },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var paymentId = await ReadIdAsync(response);

        var dto = await Client.GetFromJsonAsync<PaymentDto>($"/api/payments/{paymentId}", JsonOptions);
        dto!.Status.Should().Be(PaymentStatus.Approved);
    }

    [Fact]
    public async Task PostPayment_CreditCard_WithoutCardData_Returns400()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/payments", new
        {
            OrderId = orderId,
            Method = "CreditCard",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostPayment_OtherCustomer_Returns403()
    {
        var (_, orderId) = await SeedOrderAsync();

        AsCustomer(Guid.NewGuid());
        var response = await Client.PostAsJsonAsync("/api/payments", new
        {
            OrderId = orderId,
            Method = "CreditCard",
        });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SimulateApproval_AdminOnly_MovesOrderToPaid()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var createResponse = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        createResponse.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(createResponse);

        AsAdmin();
        var approve = await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", content: null);
        approve.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var payment = await Client.GetFromJsonAsync<PaymentDto>($"/api/payments/{paymentId}", JsonOptions);
        payment!.Status.Should().Be(PaymentStatus.Approved);
        payment.ProcessedAt.Should().NotBeNull();

        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        order!.Status.Should().Be(OrderStatus.Paid);
    }

    [Fact]
    public async Task SimulateApproval_CustomerToken_Returns403()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var createResponse = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        createResponse.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(createResponse);

        AsCustomer(customerId);
        var approve = await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", content: null);
        approve.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SimulateRefusal_AdminOnly_RefusesPayment()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var createResponse = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        createResponse.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(createResponse);

        AsAdmin();
        var refuse = await Client.PostAsJsonAsync(
            $"/api/payments/{paymentId}/simulate-refusal",
            new { Reason = "saldo insuficiente" });
        refuse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var payment = await Client.GetFromJsonAsync<PaymentDto>($"/api/payments/{paymentId}", JsonOptions);
        payment!.Status.Should().Be(PaymentStatus.Refused);
        payment.RefusalReason.Should().Contain("saldo");
    }

    [Fact]
    public async Task GetPayment_ByOtherCustomer_Returns403()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var createResponse = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        createResponse.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(createResponse);

        AsCustomer(Guid.NewGuid());
        var response = await Client.GetAsync($"/api/payments/{paymentId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---- Phase 13: orderNumber filter (refund moved to OrdersEndpointsTests) ----

    [Fact]
    public async Task SearchPayments_ByOrderNumber_MatchesPartial()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var createResponse = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        createResponse.EnsureSuccessStatusCode();

        AsAdmin();
        var orderDto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        // Use the trailing portion of the order number (ms timestamp) to
        // avoid colliding with other tests' orders sharing the same prefix.
        var uniqueTail = orderDto!.OrderNumber[^8..];

        var list = await Client.GetFromJsonAsync<PagedResponse<PaymentDto>>(
            $"/api/payments?orderNumber={uniqueTail}", JsonOptions);

        list!.Data.Should().NotBeEmpty();
        list.Data.Should().Contain(p => p.OrderId == orderId);
    }
}
