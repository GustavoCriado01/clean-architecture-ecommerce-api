using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Common;
using Store.Application.Products.Commands;
using Store.Application.Products.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class ProductsEndpointsTests : IntegrationTestBase
{
    public ProductsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task PostProduct_AdminWithValidPayload_Creates()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        AsAdmin();

        var sku = UniqueSku("PRD");
        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "Mouse Gamer",
            Description = "ótimo",
            Sku = sku,
            Price = 199.90m,
            Currency = "BRL",
            Stock = 10,
            CategoryId = categoryId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ReadIdAsync(response);
        id.Should().NotBeEmpty();

        Anonymous();
        var dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{id}", JsonOptions);
        dto.Should().NotBeNull();
        dto!.Sku.Should().Be(sku);
        dto.Stock.Should().Be(10);
        dto.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task PostProduct_DuplicateSku_Returns400ProblemDetails()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("DUP");
        await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "Outro",
            Description = "outra desc",
            Sku = sku,
            Price = 10m,
            Currency = "BRL",
            Stock = 1,
            CategoryId = categoryId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task PostProduct_CategoryNotFound_Returns404()
    {
        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "Fantasma",
            Description = "",
            Sku = UniqueSku("GHOST"),
            Price = 1m,
            Currency = "BRL",
            Stock = 1,
            CategoryId = Guid.NewGuid(),
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PutProduct_AdminUpdate_NoContent_AndPersists()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("PUTONE");
        var productId = await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        var response = await Client.PutAsJsonAsync($"/api/products/{productId}", new
        {
            Name = "Nome Atualizado",
            Description = "nova desc",
            Sku = sku, // mantém o SKU atual
            Price = 250m,
            Currency = "BRL",
            PromotionalPrice = (decimal?)200m,
            CategoryId = categoryId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        dto!.Name.Should().Be("Nome Atualizado");
        dto.Price.Amount.Should().Be(250m);
        dto.PromotionalPrice!.Amount.Should().Be(200m);
        dto.EffectivePrice.Amount.Should().Be(200m);
    }

    // BUGFIX SPRINT — SKU é editável (mantém atual ou troca por inédito).
    [Fact]
    public async Task PutProduct_ChangeSku_PersistsNewSku()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var oldSku = UniqueSku("OLDSKU");
        var newSku = UniqueSku("NEWSKU");
        var productId = await CreateProductAsAdminAsync(categoryId, sku: oldSku);

        AsAdmin();
        var response = await Client.PutAsJsonAsync($"/api/products/{productId}", new
        {
            Name = "Nome Atualizado",
            Description = "nova desc",
            Sku = newSku,
            Price = 100m,
            Currency = "BRL",
            PromotionalPrice = (decimal?)null,
            CategoryId = categoryId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        dto!.Sku.Should().Be(newSku);
    }

    [Fact]
    public async Task PutProduct_SkuOfAnotherProduct_Returns400()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var existingSku = UniqueSku("EXISTS");
        await CreateProductAsAdminAsync(categoryId, sku: existingSku);

        var targetSku = UniqueSku("TARGET");
        var targetId = await CreateProductAsAdminAsync(categoryId, sku: targetSku);

        AsAdmin();
        var response = await Client.PutAsJsonAsync($"/api/products/{targetId}", new
        {
            Name = "Tentativa",
            Description = "x",
            Sku = existingSku, // duplica SKU
            Price = 100m,
            Currency = "BRL",
            PromotionalPrice = (decimal?)null,
            CategoryId = categoryId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PatchStock_Increase_UpdatesStock()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 5);

        AsAdmin();
        var response = await Client.PatchAsJsonAsync(
            $"/api/products/{productId}/stock",
            new { Quantity = 7, Adjustment = (int)StockAdjustment.Increase, Reason = "Entrada de mercadoria" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        dto!.Stock.Should().Be(12);
    }

    [Fact]
    public async Task PatchStock_DecreaseExceedingStock_Returns409Domain()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 2);

        AsAdmin();
        var response = await Client.PatchAsJsonAsync(
            $"/api/products/{productId}/stock",
            new { Quantity = 100, Adjustment = (int)StockAdjustment.Decrease, Reason = "Correção de inventário" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PatchDeactivateThenActivate_TogglesIsActive()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        (await Client.PatchAsync($"/api/products/{productId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        dto!.IsActive.Should().BeFalse();

        AsAdmin();
        (await Client.PatchAsync($"/api/products/{productId}/activate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        dto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        dto!.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetProductById_NotFound_Returns404()
    {
        Anonymous();
        var response = await Client.GetAsync($"/api/products/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListAndSearchProducts_ReturnPagedResult()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku1 = UniqueSku("LIST");
        var sku2 = UniqueSku("LIST");
        await CreateProductAsAdminAsync(categoryId, sku: sku1);
        await CreateProductAsAdminAsync(categoryId, sku: sku2);

        Anonymous();
        var list = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            "/api/products?page=1&pageSize=50", JsonOptions);
        list!.Data.Count.Should().BeGreaterThanOrEqualTo(2);

        var search = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            $"/api/products/search?categoryId={categoryId}&isActive=true&page=1&pageSize=50", JsonOptions);
        search!.Data.Should().OnlyContain(p => p.CategoryId == categoryId);
        search.Data.Should().Contain(p => p.Sku == sku1);
        search.Data.Should().Contain(p => p.Sku == sku2);
    }

    [Fact]
    public async Task PostProduct_NoToken_Returns401()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "x",
            Description = "",
            Sku = UniqueSku(),
            Price = 1m,
            Currency = "BRL",
            Stock = 1,
            CategoryId = Guid.NewGuid(),
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostProduct_CustomerToken_Returns403()
    {
        AsCustomer(Guid.NewGuid());
        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "x",
            Description = "",
            Sku = UniqueSku(),
            Price = 1m,
            Currency = "BRL",
            Stock = 1,
            CategoryId = Guid.NewGuid(),
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // BUGFIX SPRINT — bug 2: endpoint de autocomplete de SKUs.
    [Fact]
    public async Task GetSkusSearch_Admin_ReturnsMatchingSkus()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("AUTOCMP");
        await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        var prefix = sku[..6]; // primeiros 6 chars devem matchear via ILike
        var response = await Client.GetAsync($"/api/products/skus/search?term={prefix}&limit=5");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var matches = await response.Content.ReadFromJsonAsync<List<string>>(JsonOptions);
        matches.Should().NotBeNull();
        matches!.Should().Contain(sku);
    }

    [Fact]
    public async Task GetSkusSearch_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/products/skus/search?term=X");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // BUGFIX SPRINT — endpoint paginado para o SkuCombobox no admin.
    [Fact]
    public async Task GetSkus_Admin_ReturnsPagedPayloadWithProductMetadata()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("RICH");
        await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        var prefix = sku[..6];
        var response = await Client.GetAsync($"/api/products/skus?search={prefix}&page=1&pageSize=10");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<SkuSuggestionDto>>(JsonOptions);
        page.Should().NotBeNull();
        page!.Data.Should().Contain(p => p.Sku == sku);

        var match = page.Data.First(p => p.Sku == sku);
        match.ProductId.Should().NotBeEmpty();
        match.ProductName.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetSkus_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/products/skus?search=ABC&page=1&pageSize=10");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
