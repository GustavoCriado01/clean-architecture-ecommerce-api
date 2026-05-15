using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AuthAndAuthorizationTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public AuthAndAuthorizationTests(PostgresFixture postgres) => _postgres = postgres;

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(_postgres);
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task GetCategories_AnonymousAllowed_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/categories");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PostCategory_NoToken_Returns401()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/categories",
            new { Name = "Eletrônicos", Slug = SlugFor("eletronicos") });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostCategory_CustomerToken_Returns403()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.CustomerToken());

        var response = await _client.PostAsJsonAsync(
            "/api/categories",
            new { Name = "Eletrônicos", Slug = SlugFor("eletronicos") });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostCategory_AdminToken_Returns201()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.AdminToken());

        var response = await _client.PostAsJsonAsync(
            "/api/categories",
            new { Name = "Eletrônicos", Slug = SlugFor("admin-create") });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static string SlugFor(string prefix) =>
        $"{prefix}-{Guid.NewGuid():N}".Substring(0, Math.Min(100, prefix.Length + 9));
}
