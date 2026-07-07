using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Infrastructure.Persistence;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Integração Melhor Envio (ADR-054): controller + RBAC + state + persistência cifrada,
/// e o fluxo OAuth completo (callback code→token→status) com o HttpClient stubado.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class MelhorEnvioIntegrationTests : IntegrationTestBase
{
    public MelhorEnvioIntegrationTests(PostgresFixture postgres) : base(postgres) { }

    private const string Base = "/api/integrations/melhor-envio";

    private const string TokenJson =
        "{\"token_type\":\"Bearer\",\"expires_in\":2592000,\"access_token\":\"AT\",\"refresh_token\":\"RT\"}";

    private sealed record StatusResponse(bool Connected, bool Sandbox, string? AccountName);
    private sealed record AuthUrlResponse(string Url);

    private sealed class TokenStubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(TokenJson, Encoding.UTF8, "application/json"),
            });
    }

    private async Task ClearCredentialsAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var all = await db.MelhorEnvioCredentials.ToListAsync();
        db.MelhorEnvioCredentials.RemoveRange(all);
        await db.SaveChangesAsync();
    }

    private static string ExtractState(string url) =>
        Uri.UnescapeDataString(url.Split("&state=")[1].Split("&scope=")[0]);

    [Fact]
    public async Task Status_AsAdmin_NotConnected_ReturnsDisconnected()
    {
        await ClearCredentialsAsync();
        AsAdmin();

        var response = await Client.GetAsync($"{Base}/status");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var status = await response.Content.ReadFromJsonAsync<StatusResponse>();
        status!.Connected.Should().BeFalse();
        status.Sandbox.Should().BeTrue();
    }

    [Fact]
    public async Task AuthorizeUrl_AsAdmin_ReturnsUrlWithOAuthParams()
    {
        AsAdmin();

        var response = await Client.GetAsync($"{Base}/authorize-url");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<AuthUrlResponse>();
        body!.Url.Should().Contain("/oauth/authorize");
        body.Url.Should().Contain("response_type=code");
        body.Url.Should().Contain("state=");
    }

    [Fact]
    public async Task Status_AsNonAdmin_Forbidden()
    {
        AsStaff("Support");

        var response = await Client.GetAsync($"{Base}/status");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Status_Anonymous_Unauthorized()
    {
        Anonymous();

        var response = await Client.GetAsync($"{Base}/status");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Callback_InvalidState_ReturnsErrorPage()
    {
        Anonymous();

        var response = await Client.GetAsync($"{Base}/callback?code=abc&state=tampered");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Não foi possível conectar");
    }

    [Fact]
    public async Task Disconnect_AsAdmin_WhenNotConnected_NoContent()
    {
        await ClearCredentialsAsync();
        AsAdmin();

        var response = await Client.PostAsync($"{Base}/disconnect", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Callback_ValidFlow_PersistsCredential_AndStatusReflectsConnected()
    {
        await ClearCredentialsAsync();

        // Host com o HttpClient do Melhor Envio stubado (token OAuth fixo).
        var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddHttpClient<MelhorEnvioClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => new TokenStubHandler())));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.AdminToken());

        // 1) obtém a authorize URL (com state assinado) e extrai o state
        var authResp = await client.GetAsync($"{Base}/authorize-url");
        authResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var authUrl = (await authResp.Content.ReadFromJsonAsync<AuthUrlResponse>())!.Url;
        var state = ExtractState(authUrl);

        // 2) callback troca o code por token (stub) e persiste a credencial cifrada
        var callbackResp = await client.GetAsync(
            $"{Base}/callback?code=the-code&state={Uri.EscapeDataString(state)}");
        callbackResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) status agora reflete conectado
        var statusResp = await client.GetAsync($"{Base}/status");
        var status = await statusResp.Content.ReadFromJsonAsync<StatusResponse>();
        status!.Connected.Should().BeTrue();

        await ClearCredentialsAsync(); // limpa para não afetar outros testes
    }
}
