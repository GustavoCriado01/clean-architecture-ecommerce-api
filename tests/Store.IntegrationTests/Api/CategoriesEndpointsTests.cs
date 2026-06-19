using System.Net;
using System.Net.Http.Json;
using Store.Application.Categories.Dtos;
using Store.Application.Products.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class CategoriesEndpointsTests : IntegrationTestBase
{
    public CategoriesEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task PostCategory_AdminWithValidPayload_Creates()
    {
        AsAdmin();
        var slug = UniqueSlug("eletronicos");
        var response = await Client.PostAsJsonAsync("/api/categories", new { Name = "Eletrônicos", Slug = slug });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ReadIdAsync(response);
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task PostCategory_DuplicateSlug_Returns400()
    {
        AsAdmin();
        var slug = UniqueSlug("dup");
        (await Client.PostAsJsonAsync("/api/categories", new { Name = "Primeira", Slug = slug }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await Client.PostAsJsonAsync("/api/categories", new { Name = "Segunda", Slug = slug });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task PostCategory_InvalidPayload_Returns400ValidationProblem()
    {
        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/categories", new { Name = "x", Slug = "y" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Name");
        body.Should().Contain("Slug");
    }

    [Fact]
    public async Task GetCategoryBySlug_Anonymous_Returns200()
    {
        var slug = UniqueSlug("anon");
        await CreateCategoryAsAdminAsync(slug);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<CategoryDto>($"/api/categories/{slug}", JsonOptions);
        dto.Should().NotBeNull();
        dto!.Slug.Should().Be(slug);
        dto.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetCategoryBySlug_Unknown_Returns404()
    {
        Anonymous();
        var response = await Client.GetAsync($"/api/categories/{UniqueSlug("ghost")}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PutCategory_Admin_UpdatesNameAndSlug()
    {
        var oldSlug = UniqueSlug("old");
        var id = await CreateCategoryAsAdminAsync(oldSlug);

        AsAdmin();
        var newSlug = UniqueSlug("new");
        var response = await Client.PutAsJsonAsync($"/api/categories/{id}", new { Name = "Renomeada", Slug = newSlug });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<CategoryDto>($"/api/categories/{newSlug}", JsonOptions);
        dto!.Name.Should().Be("Renomeada");
    }

    [Fact]
    public async Task PatchDeactivateThenActivate_TogglesIsActive()
    {
        var slug = UniqueSlug("toggle");
        var id = await CreateCategoryAsAdminAsync(slug);

        AsAdmin();
        (await Client.PatchAsync($"/api/categories/{id}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var dto = await Client.GetFromJsonAsync<CategoryDto>($"/api/categories/{slug}", JsonOptions);
        dto!.IsActive.Should().BeFalse();

        AsAdmin();
        (await Client.PatchAsync($"/api/categories/{id}/activate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        dto = await Client.GetFromJsonAsync<CategoryDto>($"/api/categories/{slug}", JsonOptions);
        dto!.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ListCategories_Anonymous_ReturnsCreatedItem()
    {
        var slug = UniqueSlug("list");
        await CreateCategoryAsAdminAsync(slug);

        Anonymous();
        var list = await Client.GetFromJsonAsync<List<CategoryDto>>("/api/categories", JsonOptions);
        list.Should().NotBeNull();
        list!.Should().Contain(c => c.Slug == slug);
    }

    // BUGFIX SPRINT — bug 1: o cascade categoria → produtos deve ocorrer no mesmo
    // request HTTP (transação Application), sem precisar de chamadas adicionais.
    [Fact]
    public async Task DeactivateCategory_CascadesToActiveProducts()
    {
        var categoryId = await CreateCategoryAsAdminAsync(UniqueSlug("cascade-off"));
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        var response = await Client.PatchAsync($"/api/categories/{categoryId}/deactivate", null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var product = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        product!.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ActivateCategory_CascadesReactivationToProducts()
    {
        var categoryId = await CreateCategoryAsAdminAsync(UniqueSlug("cascade-on"));
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        (await Client.PatchAsync($"/api/categories/{categoryId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Client.PatchAsync($"/api/categories/{categoryId}/activate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        var product = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        product!.IsActive.Should().BeTrue();
    }
}
