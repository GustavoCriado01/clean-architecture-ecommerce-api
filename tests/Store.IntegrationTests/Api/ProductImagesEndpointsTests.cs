using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Store.Application.Products.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class ProductImagesEndpointsTests : IntegrationTestBase
{
    public ProductImagesEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    // PNG real gerado em runtime (8x8) — ImageSharp decodifica e reencoda p/ WebP.
    private static readonly byte[] SamplePng = CreateSamplePng();

    private static byte[] CreateSamplePng()
    {
        using var image = new Image<Rgba32>(8, 8, new Rgba32(10, 120, 200));
        using var ms = new MemoryStream();
        image.Save(ms, new PngEncoder());
        return ms.ToArray();
    }

    private static MultipartFormDataContent ImageContent(string fileName = "foto.png", string contentType = "image/png", byte[]? bytes = null)
    {
        var file = new ByteArrayContent(bytes ?? SamplePng);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent
        {
            { file, "file", fileName },
        };
        return form;
    }

    [Fact]
    public async Task UploadImage_Admin_Creates_AndIsMain()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        var response = await Client.PostAsync($"/api/products/{productId}/images", ImageContent());

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: body);
        var dto = await response.Content.ReadFromJsonAsync<ProductImageDto>(JsonOptions);
        dto.Should().NotBeNull();
        dto!.IsMain.Should().BeTrue();
        dto.ContentType.Should().Be("image/webp");
        dto.Url.Should().Contain($"product-images/{productId}/");
        dto.SizeBytes.Should().BeGreaterThan(0);
    }

    // Regressão do bug "imagem não renderiza": a API precisa devolver uma URL
    // PÚBLICA e ABSOLUTA (http/https), nunca a StorageKey crua nem um caminho
    // relativo — caso contrário o <img src> do frontend não carrega.
    [Fact]
    public async Task UploadImage_Returns_AbsolutePublicUrl_NotStorageKey()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        var dto = await (await Client.PostAsync($"/api/products/{productId}/images", ImageContent()))
            .Content.ReadFromJsonAsync<ProductImageDto>(JsonOptions);

        dto.Should().NotBeNull();
        // URL absoluta e bem-formada (http/https), não um storage key relativo.
        Uri.IsWellFormedUriString(dto!.Url, UriKind.Absolute).Should().BeTrue(
            because: $"a URL pública deve ser absoluta, veio: '{dto.Url}'");
        dto.Url.Should().StartWith("http");
        // O storage key sozinho começaria com "product-images/..."; a URL não.
        dto.Url.Should().NotStartWith("product-images/");
        if (dto.ThumbnailUrl is not null)
        {
            Uri.IsWellFormedUriString(dto.ThumbnailUrl, UriKind.Absolute).Should().BeTrue();
            dto.ThumbnailUrl.Should().StartWith("http");
        }
    }

    [Fact]
    public async Task UploadImage_InvalidContentType_Returns400()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        var response = await Client.PostAsync(
            $"/api/products/{productId}/images",
            ImageContent(fileName: "a.pdf", contentType: "application/pdf"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadImage_Anonymous_Returns401()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        Anonymous();
        var response = await Client.PostAsync($"/api/products/{productId}/images", ImageContent());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FullLifecycle_Upload_List_SetMain_Delete()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        AsAdmin();
        var first = await (await Client.PostAsync($"/api/products/{productId}/images", ImageContent("1.png")))
            .Content.ReadFromJsonAsync<ProductImageDto>(JsonOptions);
        var second = await (await Client.PostAsync($"/api/products/{productId}/images", ImageContent("2.png")))
            .Content.ReadFromJsonAsync<ProductImageDto>(JsonOptions);

        // List (público).
        Anonymous();
        var list = (await Client.GetFromJsonAsync<List<ProductImageDto>>($"/api/products/{productId}/images", JsonOptions))!;
        list.Should().HaveCount(2);
        list.Single(i => i.Id == first!.Id).IsMain.Should().BeTrue();

        // Product DTO traz as imagens; summary traz a main.
        var product = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        product!.Images.Should().HaveCount(2);

        // Define a segunda como principal.
        AsAdmin();
        var patch = await Client.PatchAsync($"/api/products/{productId}/images/{second!.Id}/main", null);
        patch.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        list = (await Client.GetFromJsonAsync<List<ProductImageDto>>($"/api/products/{productId}/images", JsonOptions))!;
        list.Single(i => i.Id == second.Id).IsMain.Should().BeTrue();
        list.Single(i => i.Id == first!.Id).IsMain.Should().BeFalse();

        // Remove a principal: a outra deve virar principal.
        AsAdmin();
        var delete = await Client.DeleteAsync($"/api/products/{productId}/images/{second.Id}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        Anonymous();
        list = (await Client.GetFromJsonAsync<List<ProductImageDto>>($"/api/products/{productId}/images", JsonOptions))!;
        list.Should().ContainSingle();
        list[0].Id.Should().Be(first!.Id);
        list[0].IsMain.Should().BeTrue();
    }
}
