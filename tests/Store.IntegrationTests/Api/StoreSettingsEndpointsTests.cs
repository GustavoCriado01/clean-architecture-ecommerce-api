using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Store.Application.Settings.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class StoreSettingsEndpointsTests : IntegrationTestBase
{
    public StoreSettingsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private static readonly byte[] SamplePng = CreateSamplePng();

    private static byte[] CreateSamplePng()
    {
        using var image = new Image<Rgba32>(16, 8, new Rgba32(30, 90, 200));
        using var ms = new MemoryStream();
        image.Save(ms, new PngEncoder());
        return ms.ToArray();
    }

    private static MultipartFormDataContent ImageContent(
        string fileName = "asset.png", string contentType = "image/png", byte[]? bytes = null)
    {
        var file = new ByteArrayContent(bytes ?? SamplePng);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    [Fact]
    public async Task Put_Admin_PersistsAndEchoesValues()
    {
        AsAdmin();
        var payload = new
        {
            StoreName = "Loja QA",
            PrimaryColor = "#16a34a",
            WebsiteUrl = "https://qa.example.com",
            SupportEmail = "ajuda@qa.example.com",
        };

        var put = await Client.PutAsJsonAsync("/api/store-settings", payload);
        put.StatusCode.Should().Be(HttpStatusCode.OK);

        var dto = await Client.GetFromJsonAsync<StoreSettingsDto>("/api/store-settings", JsonOptions);
        dto.Should().NotBeNull();
        dto!.StoreName.Should().Be("Loja QA");
        dto.PrimaryColor.Should().Be("#16a34a");
        dto.WebsiteUrl.Should().Be("https://qa.example.com");
        dto.SupportEmail.Should().Be("ajuda@qa.example.com");
    }

    [Fact]
    public async Task Put_InvalidColor_Returns400()
    {
        AsAdmin();
        var response = await Client.PutAsJsonAsync("/api/store-settings", new { PrimaryColor = "vermelho" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Get_Anonymous_IsRejected()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/store-settings");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    // ---- Assets: logo / banner da home --------------------------------------

    [Fact]
    public async Task UploadLogo_Admin_SetsAbsoluteUrl_AndStoreAssetKey()
    {
        AsAdmin();
        var response = await Client.PostAsync("/api/store-settings/logo", ImageContent());
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var dto = await response.Content.ReadFromJsonAsync<StoreSettingsDto>(JsonOptions);
        dto!.LogoUrl.Should().NotBeNullOrWhiteSpace();
        dto.LogoUrl.Should().Contain("store-assets/logo.webp");
        dto.LogoUrl.Should().Contain("?v=");          // cache busting
        Uri.IsWellFormedUriString(dto.LogoUrl, UriKind.Absolute).Should().BeTrue();
    }

    [Fact]
    public async Task UploadHomeHero_Admin_SetsAbsoluteUrl()
    {
        AsAdmin();
        var dto = await (await Client.PostAsync("/api/store-settings/home-hero", ImageContent()))
            .Content.ReadFromJsonAsync<StoreSettingsDto>(JsonOptions);

        dto!.HomeHeroImageUrl.Should().NotBeNullOrWhiteSpace();
        dto.HomeHeroImageUrl.Should().Contain("store-assets/home-hero.webp");
    }

    [Fact]
    public async Task UploadLogo_InvalidType_Returns400()
    {
        AsAdmin();
        var response = await Client.PostAsync(
            "/api/store-settings/logo", ImageContent("a.pdf", "application/pdf"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadLogo_Anonymous_IsRejected()
    {
        Anonymous();
        var response = await Client.PostAsync("/api/store-settings/logo", ImageContent());
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UploadThenRemoveLogo_ClearsUrl()
    {
        AsAdmin();
        await Client.PostAsync("/api/store-settings/logo", ImageContent());

        var afterDelete = await (await Client.DeleteAsync("/api/store-settings/logo"))
            .Content.ReadFromJsonAsync<StoreSettingsDto>(JsonOptions);
        afterDelete!.LogoUrl.Should().BeNull();
    }

    [Fact]
    public async Task Reupload_ReplacesWithNewVersion()
    {
        AsAdmin();
        var first = await (await Client.PostAsync("/api/store-settings/logo", ImageContent()))
            .Content.ReadFromJsonAsync<StoreSettingsDto>(JsonOptions);
        await Task.Delay(2); // garante ticks diferentes na URL versionada
        var second = await (await Client.PostAsync("/api/store-settings/logo", ImageContent()))
            .Content.ReadFromJsonAsync<StoreSettingsDto>(JsonOptions);

        second!.LogoUrl.Should().NotBe(first!.LogoUrl);            // nova ?v=
        second.LogoUrl.Should().Contain("store-assets/logo.webp"); // mesma key
    }

    [Fact]
    public async Task PublicEndpoint_Anonymous_ReturnsBranding()
    {
        AsAdmin();
        await Client.PostAsync("/api/store-settings/logo", ImageContent());

        Anonymous();
        var response = await Client.GetAsync("/api/store-settings/public");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<PublicStoreSettingsDto>(JsonOptions);
        dto!.LogoUrl.Should().Contain("store-assets/logo.webp");
    }
}
