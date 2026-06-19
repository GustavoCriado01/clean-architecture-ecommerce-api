using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Store.Api.Middleware;

namespace Store.IntegrationTests.Api;

/// <summary>ADR-049: correlationId end-to-end (header + ProblemDetails).</summary>
[Collection(IntegrationCollection.Name)]
public sealed class CorrelationIdTests : IntegrationTestBase
{
    public CorrelationIdTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task Request_SemHeader_GeraEretornaCorrelationId()
    {
        Anonymous();
        var resp = await Client.GetAsync("/api/store-settings/public");

        resp.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var values).Should().BeTrue();
        var correlationId = values!.Single();
        correlationId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Request_ComHeaderValido_ReutilizaOValor()
    {
        Anonymous();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/store-settings/public");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "test-correlation-123");

        var resp = await Client.SendAsync(request);

        resp.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single().Should().Be("test-correlation-123");
    }

    [Fact]
    public async Task Request_ComHeaderInvalido_GeraNovo()
    {
        Anonymous();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/store-settings/public");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, "inv alid spaces!");

        var resp = await Client.SendAsync(request);

        var returned = resp.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        returned.Should().NotBe("inv alid spaces!");
        returned.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ProblemDetails_IncluiCorrelationId()
    {
        Anonymous();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/products/{Guid.NewGuid()}");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "pd-correlation-456");

        var resp = await Client.SendAsync(request);
        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var problem = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        problem.TryGetProperty("correlationId", out var cid).Should().BeTrue();
        cid.GetString().Should().Be("pd-correlation-456");
    }
}
