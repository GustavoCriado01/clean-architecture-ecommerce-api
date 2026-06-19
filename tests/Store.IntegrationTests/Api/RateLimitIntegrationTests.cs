using System.Net;
using System.Net.Http.Json;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Rate limiting do login. Usa uma factory dedicada com a política ligada e
/// limite baixo (as demais suítes rodam com o rate limit desligado).
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class RateLimitIntegrationTests : IntegrationTestBase
{
    public RateLimitIntegrationTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task CustomerLogin_BeyondLimit_Returns429_WithRetryAfter()
    {
        using var factory = new CustomWebApplicationFactory(Postgres, new Dictionary<string, string?>
        {
            ["RateLimiting__Enabled"] = "true",
            ["RateLimiting__CustomerLogin__PermitLimit"] = "3",
            ["RateLimiting__CustomerLogin__WindowSeconds"] = "60",
        });
        using var client = factory.CreateClient();

        async Task<HttpResponseMessage> Attempt() =>
            await client.PostAsJsonAsync("/api/auth/login",
                new { Email = "nobody@example.com", Password = "wrong-pass" });

        // 3 permites: credenciais inválidas (401), sem revelar nada.
        for (var i = 0; i < 3; i++)
            (await Attempt()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 4ª tentativa estoura o limite.
        var limited = await Attempt();
        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.Should().NotBeNull();
    }
}
