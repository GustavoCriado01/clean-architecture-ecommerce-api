using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Inventory.Dtos;
using Store.Domain.Inventory;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class InventoryMovementEndpointsTests : IntegrationTestBase
{
    public InventoryMovementEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<PagedResponse<InventoryMovementDto>> ProductMovementsAsync(Guid productId)
    {
        AsAdmin();
        return (await Client.GetFromJsonAsync<PagedResponse<InventoryMovementDto>>(
            $"/api/products/{productId}/inventory-movements?pageSize=100", JsonOptions))!;
    }

    [Fact]
    public async Task Global_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/inventory-movements");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Global_AsCustomer_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);
        var response = await Client.GetAsync("/api/inventory-movements");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateProduct_WithInitialStock_RecordsInitialStockMovement()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        var movements = await ProductMovementsAsync(productId);
        movements.Data.Should().Contain(m =>
            m.MovementType == MovementType.InitialStock && m.QuantityChange == 10 && m.ProductId == productId);
    }

    [Fact]
    public async Task ManualAdjustment_WithReason_RecordsMovement()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        AsAdmin();
        var resp = await Client.PatchAsJsonAsync($"/api/products/{productId}/stock",
            new { Quantity = 5, Adjustment = "Increase", Reason = "Entrada de mercadoria" });
        resp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var movements = await ProductMovementsAsync(productId);
        movements.Data.Should().Contain(m =>
            m.MovementType == MovementType.ManualAdjustment && m.QuantityChange == 5 && m.Reason == "Entrada de mercadoria");
    }

    [Fact]
    public async Task ManualAdjustment_WithoutReason_Returns400()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        AsAdmin();
        var resp = await Client.PatchAsJsonAsync($"/api/products/{productId}/stock",
            new { Quantity = 5, Adjustment = "Increase", Reason = "" });
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ADR-044 — saída grande (≥ 50% ou que zera) exige confirmação reforçada.
    [Fact]
    public async Task ManualAdjustment_LargeDecrease_WithoutConfirmation_Returns409()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        AsAdmin();
        var resp = await Client.PatchAsJsonAsync($"/api/products/{productId}/stock",
            new { Quantity = 6, Adjustment = "Decrease", Reason = "Inventário" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resp.Content.ReadAsStringAsync()).Should().Contain("stock_large_decrease_confirmation");
    }

    [Fact]
    public async Task ManualAdjustment_LargeDecrease_WithConfirmation_Succeeds()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        AsAdmin();
        var resp = await Client.PatchAsJsonAsync($"/api/products/{productId}/stock",
            new { Quantity = 6, Adjustment = "Decrease", Reason = "Inventário", ConfirmLargeDecrease = true });
        resp.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ManualAdjustment_ExpectedCurrentStockMismatch_Returns409()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);

        AsAdmin();
        var resp = await Client.PatchAsJsonAsync($"/api/products/{productId}/stock",
            new { Quantity = 1, Adjustment = "Increase", Reason = "Entrada", ExpectedCurrentStock = 7 });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resp.Content.ReadAsStringAsync()).Should().Contain("stock_conflict");
    }

    [Fact]
    public async Task OrderPaid_RecordsReservationCreatedAndConsumed()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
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

        var movements = await ProductMovementsAsync(productId);
        movements.Data.Should().Contain(m => m.MovementType == MovementType.ReservationCreated && m.QuantityChange == -2);
        movements.Data.Should().Contain(m => m.MovementType == MovementType.ReservationConsumed);
    }

    [Fact]
    public async Task RefundBeforeShipping_RecordsRefundMovement()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        var paymentId = await ReadIdAsync(payResp);
        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        // ADR-044 — estorno exige motivo + confirmação (número do pedido).
        var orderNumber = (await Client.GetFromJsonAsync<Store.Application.Orders.Dtos.OrderDto>($"/api/orders/{orderId}", JsonOptions))!.OrderNumber;
        (await Client.PostAsJsonAsync($"/api/orders/{orderId}/refund", new { RestockItems = true, Reason = "teste", ConfirmationText = orderNumber }))
            .EnsureSuccessStatusCode();

        var movements = await ProductMovementsAsync(productId);
        movements.Data.Should().Contain(m => m.MovementType == MovementType.Refund && m.QuantityChange == 1);
    }

    [Fact]
    public async Task Global_FiltersByTypeAndProduct()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 7);

        AsAdmin();
        // Filtro por produto + tipo InitialStock → só o movimento inicial.
        var page = await Client.GetFromJsonAsync<PagedResponse<InventoryMovementDto>>(
            $"/api/inventory-movements?productId={productId}&movementType=InitialStock", JsonOptions);
        page!.Data.Should().OnlyContain(m => m.ProductId == productId && m.MovementType == MovementType.InitialStock);
        page.Data.Should().ContainSingle();
    }

    [Fact]
    public async Task PerProduct_ReturnsOnlyThatProduct()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productA = await CreateProductAsAdminAsync(categoryId, stock: 3);
        var productB = await CreateProductAsAdminAsync(categoryId, stock: 4);

        var movementsA = await ProductMovementsAsync(productA);
        movementsA.Data.Should().NotBeEmpty();
        movementsA.Data.Should().OnlyContain(m => m.ProductId == productA);
        movementsA.Data.Should().NotContain(m => m.ProductId == productB);
    }
}
