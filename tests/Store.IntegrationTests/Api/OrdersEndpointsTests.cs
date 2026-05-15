using System.Net;
using System.Net.Http.Json;
using Store.Application.Common;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class OrdersEndpointsTests : IntegrationTestBase
{
    public OrdersEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid cartId, Guid addressId, Guid productId)> SeedReadyCartAsync(
        decimal unitPrice = 100m,
        int stock = 5,
        int quantity = 2)
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: unitPrice, stock: stock);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity);
        return (customerId, cartId, addressId, productId);
    }

    [Fact]
    public async Task PostOrder_FromValidCart_Creates()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = await ReadIdAsync(response);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.CustomerId.Should().Be(customerId);
        dto.Items.Should().NotBeEmpty();
        dto.Status.Should().Be(OrderStatus.Created);
        dto.Total.Amount.Should().BeGreaterThan(0m);
    }

    [Fact]
    public async Task PostOrder_CartFromAnotherCustomer_Returns403()
    {
        var (_, cartId, addressId, _) = await SeedReadyCartAsync();

        AsCustomer(Guid.NewGuid());
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostOrder_UnknownAddress_Returns404()
    {
        var (customerId, cartId, _, _) = await SeedReadyCartAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = Guid.NewGuid(),
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostOrder_EmptyCart_Returns400()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetOrder_OwnerOrAdmin_Returns200_OtherCustomer_Returns403()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var owner = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        owner!.Id.Should().Be(orderId);

        AsAdmin();
        var admin = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        admin!.Id.Should().Be(orderId);

        AsCustomer(Guid.NewGuid());
        var stranger = await Client.GetAsync($"/api/orders/{orderId}");
        stranger.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PatchStatus_AdminOnly_TransitionsToAwaitingPayment()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/status",
            new { NewStatus = (int)OrderStatus.AwaitingPayment });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task PatchStatus_CustomerToken_Returns403()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/status",
            new { NewStatus = (int)OrderStatus.AwaitingPayment });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PatchCancel_OwnerCanCancel_PersistsCanceledStatus()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/cancel",
            new { Reason = "mudei de ideia" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.Status.Should().Be(OrderStatus.Canceled);
    }

    [Fact]
    public async Task ListCustomerOrders_OwnerSeesOwnOrder()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var list = await Client.GetFromJsonAsync<PagedResult<OrderSummaryDto>>(
            $"/api/customers/{customerId}/orders?page=1&pageSize=50", JsonOptions);
        list!.Items.Should().Contain(o => o.Id == orderId);
    }
}
