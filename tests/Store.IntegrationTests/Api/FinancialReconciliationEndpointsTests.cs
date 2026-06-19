using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Finance.Dtos;
using Store.Domain.Finance;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Reconciliação Financeira / Fechamento (ADR-042): execução → totais → divergências +
/// revisão + RBAC. O provider fake deriva o extrato dos pagamentos internos (taxa esperada
/// não é divergência); cenários injetam divergências controladas.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class FinancialReconciliationEndpointsTests : IntegrationTestBase
{
    public FinancialReconciliationEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private static string Period() =>
        $"periodStart={DateTime.UtcNow.AddDays(-1):yyyy-MM-ddTHH:mm:ssZ}&periodEnd={DateTime.UtcNow.AddDays(1):yyyy-MM-ddTHH:mm:ssZ}";

    private object PeriodBody() => new
    {
        Provider = "Fake",
        PeriodStart = DateTime.UtcNow.AddDays(-1),
        PeriodEnd = DateTime.UtcNow.AddDays(1),
    };

    private async Task SeedApprovedPaymentAsync(decimal price = 100m, int quantity = 1)
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: price, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        var paymentId = await ReadIdAsync(payResp);
        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
    }

    private async Task<Guid> RunAsAdminAsync()
    {
        AsAdmin();
        var resp = await Client.PostAsJsonAsync("/api/admin/financial-reconciliation/runs", PeriodBody());
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        return await ReadIdAsync(resp);
    }

    [Fact]
    public async Task Run_WithMatchedPayment_CompletesWithoutDivergence()
    {
        await SeedApprovedPaymentAsync(price: 100m);

        var runId = await RunAsAdminAsync();

        var run = await Client.GetFromJsonAsync<FinancialReconciliationRunDto>(
            $"/api/admin/financial-reconciliation/runs/{runId}", JsonOptions);
        run.Should().NotBeNull();
        run!.Status.Should().Be(FinancialReconciliationStatus.Completed);
        run.TotalMatched.Should().BeGreaterThanOrEqualTo(1);
        run.TotalDivergent.Should().Be(0);
        // Taxa esperada separada: líquido = bruto - taxa; diferença líquida zero.
        run.TotalProviderFeesAmount.Amount.Should().BeGreaterThan(0);
        run.NetDifferenceAmount.Amount.Should().Be(0);
    }

    [Fact]
    public async Task ListRuns_ReturnsCreatedRun()
    {
        await SeedApprovedPaymentAsync();
        var runId = await RunAsAdminAsync();

        AsAdmin();
        var list = await Client.GetFromJsonAsync<PagedResponse<FinancialReconciliationRunDto>>(
            "/api/admin/financial-reconciliation/runs?page=1&pageSize=20", JsonOptions);
        list!.Data.Should().Contain(r => r.Id == runId);
    }

    [Fact]
    public async Task Run_AsFinance_IsAllowed()
    {
        await SeedApprovedPaymentAsync();
        AsStaff("Finance");
        var resp = await Client.PostAsJsonAsync("/api/admin/financial-reconciliation/runs", PeriodBody());
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Run_AsSupport_Forbidden()
    {
        AsStaff("Support");
        var resp = await Client.PostAsJsonAsync("/api/admin/financial-reconciliation/runs", PeriodBody());
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task List_AsAuditor_Forbidden()
    {
        AsStaff("Auditor");
        var resp = await Client.GetAsync($"/api/admin/financial-reconciliation/runs?page=1&pageSize=20");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task List_AsCustomer_Unauthorized()
    {
        AsCustomer(Guid.NewGuid());
        var resp = await Client.GetAsync($"/api/admin/financial-reconciliation/runs?page=1&pageSize=20");
        resp.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Divergence_CanBeReviewed_AndAudited()
    {
        // Fator dedicado com cenário que injeta um registro do provider sem correspondente
        // interno (MissingInternally) — divergência crítica revisável.
        var overrides = new Dictionary<string, string?>
        {
            ["FinancialReconciliation__Fake__Scenario"] = "missinginternally",
        };
        using var factory = new CustomWebApplicationFactory(Postgres, overrides);
        try
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AuthTokenHelper.AdminToken());

            var runResp = await client.PostAsJsonAsync("/api/admin/financial-reconciliation/runs", PeriodBody());
            runResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var runId = (await runResp.Content.ReadFromJsonAsync<IdResponse>(JsonOptions))!.Id;

            var items = await client.GetFromJsonAsync<PagedResponse<FinancialReconciliationItemDto>>(
                $"/api/admin/financial-reconciliation/runs/{runId}/items?page=1&pageSize=50", JsonOptions);
            var item = items!.Data.FirstOrDefault(i => i.DivergenceType == FinancialDivergenceType.MissingInternally);
            item.Should().NotBeNull();

            var review = await client.PostAsJsonAsync(
                $"/api/admin/financial-reconciliation/items/{item!.Id}/review", new { Note = "Conferido" });
            review.StatusCode.Should().Be(HttpStatusCode.NoContent);

            var detail = await client.GetFromJsonAsync<FinancialReconciliationItemDto>(
                $"/api/admin/financial-reconciliation/items/{item.Id}", JsonOptions);
            detail!.Status.Should().Be(FinancialReconciliationItemStatus.Reviewed);
            detail.ReviewNote.Should().Be("Conferido");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FinancialReconciliation__Fake__Scenario", null);
        }
    }

    private sealed record IdResponse(Guid Id);
}
