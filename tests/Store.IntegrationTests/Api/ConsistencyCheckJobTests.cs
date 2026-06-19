using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Operations;
using Store.Domain.Orders;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Job diário de consistência (ADR-043): catch-all idempotente (expira AwaitingPayment),
/// DryRun e flag Enabled. Usa fábricas dedicadas com overrides de configuração por env.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class ConsistencyCheckJobTests : IntegrationTestBase
{
    public ConsistencyCheckJobTests(PostgresFixture postgres) : base(postgres) { }

    // Cria um pedido em AwaitingPayment (pagamento Pending, sem aprovar) usando os
    // helpers da base (Client). O DB é compartilhado; a fábrica dedicada só altera config.
    private async Task<Guid> SeedAwaitingPaymentOrderAsync()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 100m, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, 1);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        // Pagamento Pending → move o pedido para AwaitingPayment (sem aprovar).
        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        return orderId;
    }

    private async Task<OrderStatus> GetOrderStatusAsync(Guid orderId)
    {
        AsAdmin();
        var dto = await Client.GetFromJsonAsync<OrderStatusView>($"/api/orders/{orderId}", JsonOptions);
        return dto!.Status;
    }

    private static async Task<ConsistencyCheckSummary> RunAsync(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IConsistencyCheckService>();
        return await service.RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task CatchAll_ExpiresAwaitingPaymentOrder_AndIsIdempotent()
    {
        var overrides = new Dictionary<string, string?> { ["Resilience__OrderPaymentExpirationMinutes"] = "0" };
        using var factory = new CustomWebApplicationFactory(Postgres, overrides);
        try
        {
            var orderId = await SeedAwaitingPaymentOrderAsync();
            (await GetOrderStatusAsync(orderId)).Should().Be(OrderStatus.AwaitingPayment);

            await RunAsync(factory);
            (await GetOrderStatusAsync(orderId)).Should().Be(OrderStatus.Expired);

            // Segunda execução não quebra nem reprocessa indevidamente.
            var second = await RunAsync(factory);
            second.Failed.Should().Be(0);
            (await GetOrderStatusAsync(orderId)).Should().Be(OrderStatus.Expired);
        }
        finally
        {
            Environment.SetEnvironmentVariable("Resilience__OrderPaymentExpirationMinutes", null);
        }
    }

    [Fact]
    public async Task DryRun_DoesNotMutateState()
    {
        var overrides = new Dictionary<string, string?>
        {
            ["Resilience__OrderPaymentExpirationMinutes"] = "0",
            ["ConsistencyCheck__DryRun"] = "true",
        };
        using var factory = new CustomWebApplicationFactory(Postgres, overrides);
        try
        {
            var orderId = await SeedAwaitingPaymentOrderAsync();

            var summary = await RunAsync(factory);

            summary.DryRun.Should().BeTrue();
            // DryRun pula o catch-all → pedido permanece AwaitingPayment.
            (await GetOrderStatusAsync(orderId)).Should().Be(OrderStatus.AwaitingPayment);
        }
        finally
        {
            Environment.SetEnvironmentVariable("Resilience__OrderPaymentExpirationMinutes", null);
            Environment.SetEnvironmentVariable("ConsistencyCheck__DryRun", null);
        }
    }

    [Fact]
    public async Task Disabled_DoesNothing()
    {
        var overrides = new Dictionary<string, string?>
        {
            ["Resilience__OrderPaymentExpirationMinutes"] = "0",
            ["ConsistencyCheck__Enabled"] = "false",
        };
        using var factory = new CustomWebApplicationFactory(Postgres, overrides);
        try
        {
            var orderId = await SeedAwaitingPaymentOrderAsync();

            var summary = await RunAsync(factory);

            summary.AutoFixed.Should().Be(0);
            summary.Scanned.Should().Be(0);
            (await GetOrderStatusAsync(orderId)).Should().Be(OrderStatus.AwaitingPayment);
        }
        finally
        {
            Environment.SetEnvironmentVariable("Resilience__OrderPaymentExpirationMinutes", null);
            Environment.SetEnvironmentVariable("ConsistencyCheck__Enabled", null);
        }
    }

    private sealed record OrderStatusView(OrderStatus Status);
}
