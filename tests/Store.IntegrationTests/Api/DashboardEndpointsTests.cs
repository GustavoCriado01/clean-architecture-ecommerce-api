using System.Net;
using System.Net.Http.Json;
using Store.Application.Dashboard.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class DashboardEndpointsTests : IntegrationTestBase
{
    public DashboardEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private static string Window(int daysBack = 1, int daysForward = 1)
    {
        var from = DateTime.UtcNow.AddDays(-daysBack).ToString("yyyy-MM-ddTHH:mm:ssZ");
        var to = DateTime.UtcNow.AddDays(daysForward).ToString("yyyy-MM-ddTHH:mm:ssZ");
        return $"from={from}&to={to}";
    }

    [Fact]
    public async Task Get_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/dashboard");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_AsCustomer_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);
        var response = await Client.GetAsync("/api/dashboard");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Get_EmptyFarPastWindow_HasDataFalse()
    {
        AsAdmin();
        var dto = await Client.GetFromJsonAsync<DashboardDto>(
            "/api/dashboard?from=2000-01-01T00:00:00Z&to=2000-12-31T00:00:00Z", JsonOptions);
        dto!.HasData.Should().BeFalse();
        dto.Summary.Revenue.Should().Be(0);
        dto.TopProducts.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_ReflectsNewPaidOrder_RevenueOrdersPaymentsIncrease()
    {
        AsAdmin();
        var before = await Client.GetFromJsonAsync<DashboardDto>($"/api/dashboard?{Window()}", JsonOptions);

        // Cria e paga um pedido (1 produto, qty 2, preço 100).
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 100m, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 2);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        var paymentId = await ReadIdAsync(payResp);
        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var after = await Client.GetFromJsonAsync<DashboardDto>($"/api/dashboard?{Window()}", JsonOptions);

        after!.Summary.Orders.Should().Be(before!.Summary.Orders + 1);
        after.Summary.Revenue.Should().BeGreaterThan(before.Summary.Revenue);
        after.Payments.Approved.Should().BeGreaterThan(before.Payments.Approved);
        // Agregações pesadas (top produtos/categorias) executam sem erro no Postgres.
        after.TopProducts.Should().NotBeEmpty();
        after.TopCategories.Should().NotBeEmpty();
        after.HasData.Should().BeTrue();
    }
}
