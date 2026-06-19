using System.Net;
using System.Net.Http.Json;
using Store.Application.Carts.Dtos;
using Store.Application.Orders.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class CartsEndpointsTests : IntegrationTestBase
{
    public CartsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task PostCart_Customer_Creates()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var response = await Client.PostAsync("/api/carts", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ReadIdAsync(response);
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task PostCart_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.PostAsync("/api/carts", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetCart_OtherCustomer_Returns403()
    {
        var ownerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(ownerId);

        AsCustomer(Guid.NewGuid());
        var response = await Client.GetAsync($"/api/carts/{cartId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AddItem_ValidProduct_UpdatesTotal()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 50m, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);

        await AddCartItemAsync(customerId, cartId, productId, quantity: 2);

        AsCustomer(customerId);
        var dto = await Client.GetFromJsonAsync<CartDto>($"/api/carts/{cartId}", JsonOptions);
        dto.Should().NotBeNull();
        dto!.Items.Should().ContainSingle(i => i.ProductId == productId && i.Quantity == 2);
        dto.Total.Amount.Should().Be(100m);
    }

    [Fact]
    public async Task AddItem_ExceedingStock_Returns400OrConflict()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 1);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync(
            $"/api/carts/{cartId}/items",
            new { ProductId = productId, Quantity = 99 });

        ((int)response.StatusCode).Should().BeOneOf(400, 409);
    }

    [Fact]
    public async Task UpdateItemQuantity_ChangesQuantityAndTotal()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 20m, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);

        AsCustomer(customerId);
        var response = await Client.PatchAsJsonAsync(
            $"/api/carts/{cartId}/items/{productId}",
            new { Quantity = 3 });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CartDto>($"/api/carts/{cartId}", JsonOptions);
        dto!.Items.Single().Quantity.Should().Be(3);
        dto.Total.Amount.Should().Be(60m);
    }

    [Fact]
    public async Task RemoveItem_RemovesFromCart()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);

        AsCustomer(customerId);
        var response = await Client.DeleteAsync($"/api/carts/{cartId}/items/{productId}");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CartDto>($"/api/carts/{cartId}", JsonOptions);
        dto!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ClearCart_EmptiesItems()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var p1 = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var p2 = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, p1, quantity: 1);
        await AddCartItemAsync(customerId, cartId, p2, quantity: 2);

        AsCustomer(customerId);
        var response = await Client.DeleteAsync($"/api/carts/{cartId}/items");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CartDto>($"/api/carts/{cartId}", JsonOptions);
        dto!.Items.Should().BeEmpty();
        dto.Total.Amount.Should().Be(0m);
    }

    [Fact]
    public async Task Sync_UnionsLocalCartWithBackend_KeepingMaxQuantity()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productB = await CreateProductAsAdminAsync(categoryId, price: 10m, stock: 100);
        var productC = await CreateProductAsAdminAsync(categoryId, price: 20m, stock: 100);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productB, quantity: 3); // backend B:3

        AsCustomer(customerId);
        // Local (anônimo): B:2 (max→3), C:5 (novo).
        var response = await Client.PostAsJsonAsync("/api/carts/sync", new
        {
            items = new[]
            {
                new { productId = productB, quantity = 2 },
                new { productId = productC, quantity = 5 },
            },
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<CartDto>(JsonOptions);

        dto!.Items.Should().Contain(i => i.ProductId == productB && i.Quantity == 3);
        dto.Items.Should().Contain(i => i.ProductId == productC && i.Quantity == 5);
        dto.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReplaceItems_OverwritesCartContents()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var oldProduct = await CreateProductAsAdminAsync(categoryId, stock: 10);
        var newProduct = await CreateProductAsAdminAsync(categoryId, price: 15m, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, oldProduct, quantity: 2);

        AsCustomer(customerId);
        var response = await Client.PutAsJsonAsync("/api/carts/items", new
        {
            items = new[] { new { productId = newProduct, quantity = 3 } },
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<CartDto>(JsonOptions);

        dto!.Items.Should().ContainSingle(i => i.ProductId == newProduct && i.Quantity == 3);
        dto.Items.Should().NotContain(i => i.ProductId == oldProduct);
    }

    [Fact]
    public async Task Sync_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/carts/sync", new { items = Array.Empty<object>() });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CouponPreview_UnknownCoupon_ReturnsInvalid()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 100m, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync(
            $"/api/carts/{cartId}/coupon/preview",
            new { CouponCode = "DOES-NOT-EXIST" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<ApplyCouponPreviewDto>(JsonOptions);
        dto!.IsValid.Should().BeFalse();
        dto.InvalidReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ShippingCalculate_KnownAddress_ReturnsCost()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 50m, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 2);

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync(
            $"/api/carts/{cartId}/shipping/calculate",
            new { ShippingAddressId = addressId });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<ShippingQuoteDto>(JsonOptions);
        dto!.Cost.Amount.Should().BeGreaterThanOrEqualTo(0m);
    }
}
