using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Categories.Dtos;
using Store.Application.Coupons.Dtos;
using Store.Application.Products.Dtos;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Cobertura de ponta a ponta do delete lógico (ADR-038): Store oculta removidos,
/// Admin consulta com filtro, restore com conflito, RBAC e bloqueios de uso.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class SoftDeleteEndpointsTests : IntegrationTestBase
{
    public SoftDeleteEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    // ---- Produto -----------------------------------------------------------

    [Fact]
    public async Task DeleteProduct_HidesFromStore_ButVisibleInAdminDeletedFilter()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("DEL");
        var productId = await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        (await Client.DeleteAsync($"/api/products/{productId}?reason=fora+de+linha"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Store: detalhe 404 e ausente na busca.
        Anonymous();
        (await Client.GetAsync($"/api/products/{productId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var search = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            $"/api/products/search?categoryId={categoryId}&page=1&pageSize=50", JsonOptions);
        search!.Data.Should().NotContain(p => p.Id == productId);

        // Admin: visível com filtro "deleted".
        AsAdmin();
        var adminList = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            $"/api/products/admin?categoryId={categoryId}&status=deleted&page=1&pageSize=50", JsonOptions);
        adminList!.Data.Should().Contain(p => p.Id == productId && p.IsDeleted);
    }

    [Fact]
    public async Task RestoreProduct_BringsItBackToStore()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        await Client.DeleteAsync($"/api/products/{productId}");
        (await Client.PostAsync($"/api/products/{productId}/restore", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        (await Client.GetAsync($"/api/products/{productId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteProduct_AsSupport_Forbidden()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsStaff("Support");
        (await Client.DeleteAsync($"/api/products/{productId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RestoreProduct_WhenSkuReusedByActiveProduct_Returns409()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var sku = UniqueSku("REUSE");
        var firstId = await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        await Client.DeleteAsync($"/api/products/{firstId}");

        // Novo produto ativo reaproveita o SKU (índice único filtrado permite).
        await CreateProductAsAdminAsync(categoryId, sku: sku);

        AsAdmin();
        (await Client.PostAsync($"/api/products/{firstId}/restore", null))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletedProduct_CannotBeAddedToCart()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, stock: 10);
        var customerId = await RegisterCustomerAsync();
        var cartId = await CreateCartAsCustomerAsync(customerId);

        AsAdmin();
        await Client.DeleteAsync($"/api/products/{productId}");

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync(
            $"/api/carts/{cartId}/items", new { ProductId = productId, Quantity = 1 });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---- Categoria ---------------------------------------------------------

    [Fact]
    public async Task DeleteCategory_WithActiveProduct_Returns409()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        (await Client.DeleteAsync($"/api/categories/{categoryId}"))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeleteEmptyCategory_HiddenFromStore_VisibleInAdminDeletedFilter()
    {
        var categoryId = await CreateCategoryAsAdminAsync();

        AsAdmin();
        (await Client.DeleteAsync($"/api/categories/{categoryId}"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var storeList = await Client.GetFromJsonAsync<List<CategoryDto>>("/api/categories", JsonOptions);
        storeList!.Should().NotContain(c => c.Id == categoryId);

        AsAdmin();
        var adminList = await Client.GetFromJsonAsync<List<CategoryDto>>(
            "/api/categories/admin?status=deleted", JsonOptions);
        adminList!.Should().Contain(c => c.Id == categoryId && c.IsDeleted);
    }

    [Fact]
    public async Task CreateProduct_InDeletedCategory_Returns409()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        AsAdmin();
        await Client.DeleteAsync($"/api/categories/{categoryId}");

        var response = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "Produto órfão",
            Description = "x",
            Sku = UniqueSku("ORPH"),
            Price = 10m,
            Currency = "BRL",
            Stock = 1,
            CategoryId = categoryId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ---- Cliente -----------------------------------------------------------

    [Fact]
    public async Task DeletedCustomer_CannotCreateCart()
    {
        var customerId = await RegisterCustomerAsync();

        AsAdmin();
        (await Client.DeleteAsync($"/api/customers/{customerId}?reason=solicitacao"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        AsCustomer(customerId);
        (await Client.PostAsync("/api/carts", null))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletedCustomer_ExcludedFromAdminList_ButVisibleWithDeletedFilter()
    {
        var email = UniqueEmail("del");
        var customerId = await RegisterCustomerAsync(email);

        AsAdmin();
        await Client.DeleteAsync($"/api/customers/{customerId}");

        var defaultList = await Client.GetFromJsonAsync<PagedResponse<Store.Application.Customers.Dtos.CustomerSummaryDto>>(
            $"/api/customers?search={email}&page=1&pageSize=50", JsonOptions);
        defaultList!.Data.Should().NotContain(c => c.Id == customerId);

        var deletedList = await Client.GetFromJsonAsync<PagedResponse<Store.Application.Customers.Dtos.CustomerSummaryDto>>(
            $"/api/customers?search={email}&status=deleted&page=1&pageSize=50", JsonOptions);
        deletedList!.Data.Should().Contain(c => c.Id == customerId && c.IsDeleted);
    }

    [Fact]
    public async Task DeleteCustomer_AsSupport_Forbidden()
    {
        var customerId = await RegisterCustomerAsync();
        AsStaff("Support");
        (await Client.DeleteAsync($"/api/customers/{customerId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---- Cupom -------------------------------------------------------------

    [Fact]
    public async Task DeleteCoupon_HiddenFromDefaultList_VisibleWithDeletedFilter_ThenRestore()
    {
        var code = $"SOFT{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        AsAdmin();
        var create = await Client.PostAsJsonAsync("/api/coupons", new
        {
            Code = code,
            Type = "Percentage",
            Value = 10m,
        });
        create.EnsureSuccessStatusCode();
        var couponId = await ReadIdAsync(create);

        (await Client.DeleteAsync($"/api/coupons/{couponId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var defaultList = await Client.GetFromJsonAsync<PagedResponse<CouponDto>>(
            $"/api/coupons?code={code}&page=1&pageSize=50", JsonOptions);
        defaultList!.Data.Should().NotContain(c => c.Id == couponId);

        var deletedList = await Client.GetFromJsonAsync<PagedResponse<CouponDto>>(
            $"/api/coupons?code={code}&status=deleted&page=1&pageSize=50", JsonOptions);
        deletedList!.Data.Should().Contain(c => c.Id == couponId && c.IsDeleted);

        (await Client.PostAsync($"/api/coupons/{couponId}/restore", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterRestore = await Client.GetFromJsonAsync<PagedResponse<CouponDto>>(
            $"/api/coupons?code={code}&page=1&pageSize=50", JsonOptions);
        afterRestore!.Data.Should().Contain(c => c.Id == couponId && !c.IsDeleted);
    }

    [Fact]
    public async Task DeleteCoupon_AsFinance_Forbidden()
    {
        var code = $"FIN{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        AsAdmin();
        var create = await Client.PostAsJsonAsync("/api/coupons", new { Code = code, Type = "Percentage", Value = 5m });
        create.EnsureSuccessStatusCode();
        var couponId = await ReadIdAsync(create);

        AsStaff("Finance");
        (await Client.DeleteAsync($"/api/coupons/{couponId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
