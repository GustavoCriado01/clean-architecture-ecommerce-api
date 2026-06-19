using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
using Store.Application.Products.Dtos;
using Store.Application.Wishlist.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class WishlistEndpointsTests : IntegrationTestBase
{
    public WishlistEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task Toggle_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.PostAsync($"/api/wishlist/{Guid.NewGuid()}", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Toggle_AddsThenRemoves()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var first = await Client.PostAsync($"/api/wishlist/{productId}", content: null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstDto = await first.Content.ReadFromJsonAsync<WishlistToggleResultDto>(JsonOptions);
        firstDto!.IsFavorite.Should().BeTrue();

        var second = await Client.PostAsync($"/api/wishlist/{productId}", content: null);
        var secondDto = await second.Content.ReadFromJsonAsync<WishlistToggleResultDto>(JsonOptions);
        secondDto!.IsFavorite.Should().BeFalse();
    }

    [Fact]
    public async Task Toggle_UnknownProduct_Returns404()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var response = await Client.PostAsync($"/api/wishlist/{Guid.NewGuid()}", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Toggle_Twice_DoesNotDuplicate_IdsHasSingle()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        // add → remove → add: ends favorited, exactly once.
        await Client.PostAsync($"/api/wishlist/{productId}", content: null);
        await Client.PostAsync($"/api/wishlist/{productId}", content: null);
        await Client.PostAsync($"/api/wishlist/{productId}", content: null);

        var ids = await Client.GetFromJsonAsync<List<Guid>>("/api/wishlist/ids", JsonOptions);
        ids!.Count(id => id == productId).Should().Be(1);
    }

    [Fact]
    public async Task Delete_RemovesFavorite()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        await Client.PostAsync($"/api/wishlist/{productId}", content: null);

        var del = await Client.DeleteAsync($"/api/wishlist/{productId}");
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var ids = await Client.GetFromJsonAsync<List<Guid>>("/api/wishlist/ids", JsonOptions);
        ids!.Should().NotContain(productId);
    }

    [Fact]
    public async Task List_ReturnsMostRecentFirst_AndIsFavoriteTrue()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var first = await CreateProductAsAdminAsync(categoryId);
        var second = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        await Client.PostAsync($"/api/wishlist/{first}", content: null);
        await Task.Delay(20);
        await Client.PostAsync($"/api/wishlist/{second}", content: null);

        var page = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>("/api/wishlist", JsonOptions);
        page!.Total.Should().Be(2);
        page.Data[0].Id.Should().Be(second); // mais recente primeiro
        page.Data[1].Id.Should().Be(first);
        page.Data.Should().OnlyContain(p => p.IsFavorite);
    }

    [Fact]
    public async Task List_Paginates()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        for (var i = 0; i < 3; i++)
        {
            var productId = await CreateProductAsAdminAsync(categoryId);
            await Client.PostAsync($"/api/wishlist/{productId}", content: null);
        }

        var page = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            "/api/wishlist?page=1&pageSize=2", JsonOptions);
        page!.Total.Should().Be(3);
        page.Data.Should().HaveCount(2);
        page.PageSize.Should().Be(2);
        page.TotalPages.Should().Be(2);
    }

    [Fact]
    public async Task Merge_UnionsLocalAndBackend_NoDuplicates()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productA = await CreateProductAsAdminAsync(categoryId);
        var productB = await CreateProductAsAdminAsync(categoryId);
        var productC = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        // Backend já tem B e C.
        await Client.PostAsync($"/api/wishlist/{productB}", content: null);
        await Client.PostAsync($"/api/wishlist/{productC}", content: null);

        // Local (anônimo) tinha A e B → merge deve resultar em A, B, C (sem duplicar B).
        var response = await Client.PostAsJsonAsync("/api/wishlist/merge", new { productIds = new[] { productA, productB } });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var ids = await response.Content.ReadFromJsonAsync<List<Guid>>(JsonOptions);

        ids!.Should().BeEquivalentTo(new[] { productA, productB, productC });
        ids!.Count(id => id == productB).Should().Be(1);
    }

    [Fact]
    public async Task ProductSearch_AsCustomer_ReturnsIsFavorite()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        await Client.PostAsync($"/api/wishlist/{productId}", content: null);

        // Filtra pela categoria única do teste para ser determinístico no banco
        // compartilhado (sem isso, a paginação por nome pode deixar o produto fora).
        var page = await Client.GetFromJsonAsync<PagedResponse<ProductSummaryDto>>(
            $"/api/products/search?categoryId={categoryId}&page=1&pageSize=50", JsonOptions);
        page!.Data.Should().Contain(p => p.Id == productId && p.IsFavorite);
    }
}
