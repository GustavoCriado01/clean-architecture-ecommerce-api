using System.Net;
using System.Net.Http.Json;
using Store.Application.FeatureFlags;
using Store.Application.FeatureFlags.Dtos;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class FeatureFlagsEndpointsTests : IntegrationTestBase
{
    public FeatureFlagsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task SetFlagAsync(string key, bool enabled, string? reason)
    {
        AsAdmin();
        var resp = await Client.PutAsJsonAsync($"/api/admin/feature-flags/{key}", new { isEnabled = enabled, reason });
        resp.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task List_AsAdmin_ReturnsSeededFlags()
    {
        AsAdmin();
        var flags = await Client.GetFromJsonAsync<List<FeatureFlagDto>>("/api/admin/feature-flags", JsonOptions);
        flags.Should().NotBeNull();
        flags!.Should().Contain(f => f.Key == FeatureFlagKeys.Payments.FastCheckoutEnabled);
    }

    [Fact]
    public async Task Set_CriticalWithoutReason_IsBlocked()
    {
        AsAdmin();
        var resp = await Client.PutAsJsonAsync(
            $"/api/admin/feature-flags/{FeatureFlagKeys.Payments.FastCheckoutEnabled}",
            new { isEnabled = false, reason = (string?)null });
        ((int)resp.StatusCode).Should().BeOneOf(400, 409);

        // Garante que não ficou desligada.
        await SetFlagAsync(FeatureFlagKeys.Payments.FastCheckoutEnabled, true, "restore");
    }

    [Fact]
    public async Task AdminEndpoint_AsCustomer_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);
        var resp = await Client.GetAsync("/api/admin/feature-flags");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PublicStoreSettings_IncludesOperationalBlock()
    {
        Anonymous();
        var json = await Client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/store-settings/public", JsonOptions);
        json.TryGetProperty("operational", out var op).Should().BeTrue();
        op.TryGetProperty("fastCheckoutEnabled", out _).Should().BeTrue();
    }

    [Fact]
    public async Task DisableFastCheckout_BlocksPayment_ThenRestore()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        try
        {
            await SetFlagAsync(FeatureFlagKeys.Payments.FastCheckoutEnabled, false, "Gateway instável (teste)");

            AsCustomer(customerId);
            var resp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
            resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await resp.Content.ReadAsStringAsync()).Should().Contain("feature_disabled");
        }
        finally
        {
            // Restaura para não afetar os demais testes da coleção.
            await SetFlagAsync(FeatureFlagKeys.Payments.FastCheckoutEnabled, true, "restore");
        }
    }
}
