using System.Net;
using System.Net.Http.Json;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AdminExportsEndpointsTests : IntegrationTestBase
{
    public AdminExportsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid productId)> SeedAsync()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);
        await CreateOrderAsCustomerAsync(customerId, cartId, addressId);
        return (customerId, productId);
    }

    [Fact]
    public async Task ExportProducts_Csv_AsAdmin_ReturnsCsvWithHeaders()
    {
        await SeedAsync();
        AsAdmin();
        var resp = await Client.GetAsync("/api/admin/exports/products?format=csv");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("Nome");
        body.Should().Contain("SKU");
        body.Should().Contain("Disponível");
    }

    [Fact]
    public async Task ExportProducts_Xlsx_AsAdmin_ReturnsXlsx()
    {
        await SeedAsync();
        AsAdmin();
        var resp = await Client.GetAsync("/api/admin/exports/products?format=xlsx");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
        (await resp.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ExportOrders_WithoutPeriod_Returns400()
    {
        AsAdmin();
        var resp = await Client.GetAsync("/api/admin/exports/orders?format=csv");
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ExportOrders_WithPeriod_Csv_ReturnsOk()
    {
        await SeedAsync();
        AsAdmin();
        var from = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        var to = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
        var resp = await Client.GetAsync($"/api/admin/exports/orders?format=csv&dateFrom={from}&dateTo={to}");
        resp.StatusCode.Should().Be(HttpStatusCode.OK, await resp.Content.ReadAsStringAsync());
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("Número");
        body.Should().Contain("Tem issue operacional");
    }

    [Fact]
    public async Task ExportCustomers_Csv_AsAdmin_ReturnsOk()
    {
        await SeedAsync();
        AsAdmin();
        var resp = await Client.GetAsync("/api/admin/exports/customers?format=csv");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("Anonimizado");
        body.Should().Contain("Documento"); // Administrator recebe a coluna
    }

    [Fact]
    public async Task Export_InvalidFormat_Returns400()
    {
        AsAdmin();
        var resp = await Client.GetAsync("/api/admin/exports/products?format=pdf");
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Export_AsCustomer_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);
        var resp = await Client.GetAsync("/api/admin/exports/products?format=csv");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
