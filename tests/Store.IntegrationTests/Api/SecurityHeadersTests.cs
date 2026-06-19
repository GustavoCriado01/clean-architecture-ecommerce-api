using System.Net.Http.Json;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class SecurityHeadersTests : IntegrationTestBase
{
    public SecurityHeadersTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task Responses_CarrySecurityHeaders()
    {
        Anonymous();
        var response = await Client.GetAsync("/health");

        response.Headers.TryGetValues("X-Content-Type-Options", out var nosniff).Should().BeTrue();
        nosniff!.Should().Contain("nosniff");

        response.Headers.TryGetValues("X-Frame-Options", out var frame).Should().BeTrue();
        frame!.Should().Contain("DENY");

        response.Headers.TryGetValues("Referrer-Policy", out _).Should().BeTrue();
        response.Headers.TryGetValues("Content-Security-Policy", out _).Should().BeTrue();
    }

    [Fact]
    public async Task ErrorResponses_DoNotLeakStackTrace()
    {
        // Endpoint inexistente → 404 sem stack trace no corpo.
        Anonymous();
        var response = await Client.GetAsync("/api/does-not-exist-xyz");
        var body = await response.Content.ReadAsStringAsync();

        body.Should().NotContain("at Store.");
        body.Should().NotContain("System.Exception");
    }
}
