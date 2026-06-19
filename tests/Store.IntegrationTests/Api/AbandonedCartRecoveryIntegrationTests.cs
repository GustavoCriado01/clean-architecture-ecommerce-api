using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Persistence;
using Store.Application.Carts.Dtos;
using Store.Domain.Carts;
using Store.Infrastructure.Persistence;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Recuperação de carrinho abandonado: read-model de elegibilidade, endpoint
/// público de recuperação por token e marcação de conversão no checkout.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AbandonedCartRecoveryIntegrationTests : IntegrationTestBase
{
    public AbandonedCartRecoveryIntegrationTests(PostgresFixture postgres) : base(postgres) { }

    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    private async Task<IReadOnlyList<EligibleAbandonedCart>> GetEligibleAsync(DateTime cutoff)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IAbandonedCartQueryService>();
        return await query.GetEligibleAsync(cutoff, 100, default);
    }

    private async Task<(Guid CartId, Guid CustomerId, string Email)> SeedCartWithItemAsync()
    {
        var category = await CreateCategoryAsAdminAsync();
        var product = await CreateProductAsAdminAsync(category);
        var email = UniqueEmail("abandon");
        var customerId = await RegisterCustomerAsync(email);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, product, 2);
        return (cartId, customerId, email);
    }

    [Fact]
    public async Task Eligible_CartWithItems_AppearsWhenCutoffInFuture_AndNotWhenRecent()
    {
        var (cartId, _, _) = await SeedCartWithItemAsync();

        var future = await GetEligibleAsync(Now.AddDays(1));
        future.Should().Contain(c => c.CartId == cartId);

        // Carrinho atualizado agora não é elegível para um cutoff no passado.
        var past = await GetEligibleAsync(Now.AddHours(-1));
        past.Should().NotContain(c => c.CartId == cartId);
    }

    [Fact]
    public async Task Eligible_EmptyCart_IsExcluded()
    {
        var customerId = await RegisterCustomerAsync(UniqueEmail("empty"));
        var cartId = await CreateCartAsCustomerAsync(customerId);

        var eligible = await GetEligibleAsync(Now.AddDays(1));
        eligible.Should().NotContain(c => c.CartId == cartId);
    }

    [Fact]
    public async Task Eligible_CustomerOptedOut_IsExcluded()
    {
        var (cartId, customerId, _) = await SeedCartWithItemAsync();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
            var customer = await db.Customers.FirstAsync(c => c.Id == customerId);
            customer.SetMarketingEmailConsent(false);
            await db.SaveChangesAsync();
        }

        var eligible = await GetEligibleAsync(Now.AddDays(1));
        eligible.Should().NotContain(c => c.CartId == cartId);
    }

    [Fact]
    public async Task Eligible_CartWithExistingRecovery_IsExcluded()
    {
        var (cartId, customerId, email) = await SeedCartWithItemAsync();
        await PersistRecoveryAsync(cartId, customerId, email, Now, Week, sent: true);

        var eligible = await GetEligibleAsync(Now.AddDays(1));
        eligible.Should().NotContain(c => c.CartId == cartId);
    }

    [Fact]
    public async Task Recover_ValidToken_ReturnsCart_AndMarksClicked()
    {
        var (cartId, customerId, email) = await SeedCartWithItemAsync();
        var token = await PersistRecoveryAsync(cartId, customerId, email, Now, Week, sent: true);

        Anonymous();
        var response = await Client.GetAsync($"/api/store/cart/recover?token={token}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = await response.Content.ReadFromJsonAsync<CartDto>(JsonOptions);
        cart!.Id.Should().Be(cartId);
        cart.Items.Should().ContainSingle();

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var recovery = await db.AbandonedCartRecoveries.AsNoTracking().FirstAsync(r => r.CartId == cartId);
        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Clicked);
    }

    [Fact]
    public async Task Recover_InvalidToken_Returns404()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/store/cart/recover?token=not-a-real-token");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Recover_ExpiredToken_Returns410()
    {
        var (cartId, customerId, email) = await SeedCartWithItemAsync();
        // Expira no passado: criada há 10 dias com validade de 7.
        var token = await PersistRecoveryAsync(cartId, customerId, email, Now.AddDays(-10), Week, sent: true);

        Anonymous();
        var response = await Client.GetAsync($"/api/store/cart/recover?token={token}");
        response.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [Fact]
    public async Task OrderCreatedFromRecoveredCart_MarksRecovered()
    {
        var category = await CreateCategoryAsAdminAsync();
        var product = await CreateProductAsAdminAsync(category, stock: 10);
        var email = UniqueEmail("convert");
        var customerId = await RegisterCustomerAsync(email);
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, product, 1);

        await PersistRecoveryAsync(cartId, customerId, email, Now, Week, sent: true);

        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var recovery = await db.AbandonedCartRecoveries.AsNoTracking().FirstAsync(r => r.CartId == cartId);
        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Recovered);
        recovery.RecoveredOrderId.Should().Be(orderId);
    }

    private async Task<string> PersistRecoveryAsync(
        Guid cartId, Guid customerId, string email, DateTime createdAt, TimeSpan lifetime, bool sent)
    {
        var (recovery, token) = AbandonedCartRecovery.Create(cartId, customerId, email, createdAt, lifetime);
        if (sent) recovery.MarkSent(createdAt);

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        db.AbandonedCartRecoveries.Add(recovery);
        await db.SaveChangesAsync();
        return token;
    }
}
