using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Store.Api.Common;
using Store.Application.Operations;
using Store.Application.Operations.Dtos;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Central de Alertas Operacionais (ADR-041): detecção → listagem → ações + RBAC.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class OperationalAlertsEndpointsTests : IntegrationTestBase
{
    public OperationalAlertsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task RunDetectionAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var detection = scope.ServiceProvider.GetRequiredService<IOperationalAlertDetectionService>();
        await detection.DetectAsync(500, CancellationToken.None);
    }

    private async Task<OperationalAlertDto?> FindLowStockAlertAsync(Guid productId)
    {
        AsAdmin();
        var list = await Client.GetFromJsonAsync<PagedResponse<OperationalAlertDto>>(
            $"/api/admin/operational-alerts?type=LowStock&entityId={productId}&page=1&pageSize=50", JsonOptions);
        return list!.Data.FirstOrDefault(a => a.EntityId == productId.ToString());
    }

    [Fact]
    public async Task LowStockProduct_GeneratesAlert_AndAdminCanResolve()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 1); // <= threshold (5)

        await RunDetectionAsync();

        var alert = await FindLowStockAlertAsync(productId);
        alert.Should().NotBeNull();
        alert!.Severity.Should().Be(Store.Domain.Operations.OperationalAlertSeverity.Warning);
        alert.Status.Should().Be(Store.Domain.Operations.OperationalAlertStatus.Open);

        // Acknowledge (Admin)
        AsAdmin();
        (await Client.PostAsync($"/api/admin/operational-alerts/{alert.Id}/acknowledge", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Resolve com nota (Admin)
        var resolve = await Client.PostAsJsonAsync(
            $"/api/admin/operational-alerts/{alert.Id}/resolve", new { Note = "Reposto" });
        resolve.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var detail = await Client.GetFromJsonAsync<OperationalAlertDto>(
            $"/api/admin/operational-alerts/{alert.Id}", JsonOptions);
        detail!.Status.Should().Be(Store.Domain.Operations.OperationalAlertStatus.Resolved);
        detail.ResolutionNote.Should().Be("Reposto");
    }

    [Fact]
    public async Task Detection_IsIdempotent_NoDuplicateAlerts()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 0); // out of stock

        await RunDetectionAsync();
        await RunDetectionAsync(); // segunda passada não duplica

        AsAdmin();
        var list = await Client.GetFromJsonAsync<PagedResponse<OperationalAlertDto>>(
            $"/api/admin/operational-alerts?entityId={productId}&page=1&pageSize=50", JsonOptions);
        list!.Data.Count(a => a.EntityId == productId.ToString()).Should().Be(1);
        list.Data.First(a => a.EntityId == productId.ToString()).OccurrenceCount.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Summary_ReturnsCounters()
    {
        AsAdmin();
        var summary = await Client.GetFromJsonAsync<OperationalAlertSummaryDto>(
            "/api/admin/operational-alerts/summary", JsonOptions);
        summary.Should().NotBeNull();
        summary!.OpenTotal.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task Resolve_AsSupport_Forbidden()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 1);
        await RunDetectionAsync();
        var alert = await FindLowStockAlertAsync(productId);
        alert.Should().NotBeNull();

        // Support tem ViewOperationalAlerts mas NÃO ManageOperationalAlerts.
        AsStaff("Support");
        (await Client.PostAsync($"/api/admin/operational-alerts/{alert!.Id}/resolve", null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task List_AsCustomer_Unauthorized()
    {
        AsCustomer(Guid.NewGuid());
        (await Client.GetAsync("/api/admin/operational-alerts?page=1&pageSize=20"))
            .StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }
}
