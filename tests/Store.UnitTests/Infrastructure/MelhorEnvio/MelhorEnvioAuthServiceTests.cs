using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Shipping;
using Store.Infrastructure.Options;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;
using Store.Infrastructure.Services.Vault;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Infrastructure.MelhorEnvio;

/// <summary>
/// OAuth do Melhor Envio (ADR-054): callback persiste tokens cifrados, refresh-ahead,
/// erro "não conectado" e proteção de state anti-CSRF.
/// </summary>
public class MelhorEnvioAuthServiceTests
{
    private static readonly DateTime Now = new(2026, 7, 2, 12, 0, 0, DateTimeKind.Utc);

    private const string TokenJson =
        "{\"token_type\":\"Bearer\",\"expires_in\":2592000,\"access_token\":\"AT\",\"refresh_token\":\"RT\"}";

    private sealed class Monitor<T> : Microsoft.Extensions.Options.IOptionsMonitor<T> where T : class
    {
        public Monitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<string> _json;
        public int Calls { get; private set; }
        public StubHandler(Func<string> json) => _json = json;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json(), Encoding.UTF8, "application/json"),
            });
        }
    }

    private static (MelhorEnvioAuthService svc, IMelhorEnvioCredentialRepository repo,
        IUnitOfWork uow, AesGcmSecretProtector protector, StubHandler handler)
        Build(Func<string>? json = null)
    {
        var options = new MelhorEnvioOptions
        {
            BaseUrl = "https://sandbox.melhorenvio.com.br",
            Sandbox = true,
            ClientId = "cid",
            ClientSecret = "secret",
            RedirectUri = "http://localhost:8080/api/integrations/melhor-envio/callback",
            Scopes = "cart-read shipping-calculate",
        };

        var handler = new StubHandler(json ?? (() => TokenJson));
        var http = new HttpClient(handler) { BaseAddress = new Uri(options.NormalizedBaseUrl + "/") };
        var client = new MelhorEnvioClient(http, new Monitor<MelhorEnvioOptions>(options),
            NullLogger<MelhorEnvioClient>.Instance);

        var protector = new AesGcmSecretProtector(
            Options.Create(new SecretProtectionOptions()), NullLogger<AesGcmSecretProtector>.Instance);
        var repo = Substitute.For<IMelhorEnvioCredentialRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);

        var svc = new MelhorEnvioAuthService(client, repo, protector, uow, clock,
            new Monitor<MelhorEnvioOptions>(options), NullLogger<MelhorEnvioAuthService>.Instance);

        return (svc, repo, uow, protector, handler);
    }

    private static string ExtractState(string authorizeUrl) =>
        Uri.UnescapeDataString(authorizeUrl.Split("&state=")[1].Split("&scope=")[0]);

    [Fact]
    public void BuildAuthorizeUrl_ContainsRequiredParams()
    {
        var (svc, _, _, _, _) = Build();

        var url = svc.BuildAuthorizeUrl();

        url.Should().StartWith("https://sandbox.melhorenvio.com.br/oauth/authorize?");
        url.Should().Contain("client_id=cid");
        url.Should().Contain("response_type=code");
        url.Should().Contain("state=");
        url.Should().Contain("scope=");
    }

    [Fact]
    public async Task HandleCallback_ValidState_PersistsCredential()
    {
        var (svc, repo, uow, _, handler) = Build();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((MelhorEnvioCredential?)null);
        var state = ExtractState(svc.BuildAuthorizeUrl());

        await svc.HandleCallbackAsync("the-code", state, CancellationToken.None);

        handler.Calls.Should().Be(1);
        repo.Received(1).Add(Arg.Any<MelhorEnvioCredential>());
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleCallback_TamperedState_ThrowsInvalidState()
    {
        var (svc, _, _, _, _) = Build();

        var act = () => svc.HandleCallbackAsync("code", "not-a-valid-state", CancellationToken.None);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be("melhor_envio_invalid_state");
    }

    [Fact]
    public async Task GetValidAccessToken_NotConnected_Throws()
    {
        var (svc, repo, _, _, _) = Build();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((MelhorEnvioCredential?)null);

        var act = () => svc.GetValidAccessTokenAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be("melhor_envio_not_connected");
    }

    [Fact]
    public async Task GetValidAccessToken_NearExpiry_RefreshesAndReturnsNewToken()
    {
        var (svc, repo, uow, protector, handler) = Build(() =>
            "{\"token_type\":\"Bearer\",\"expires_in\":2592000,\"access_token\":\"AT2\",\"refresh_token\":\"RT2\"}");

        // Access token expira em 1 dia (dentro da folga de 2 dias) → força refresh.
        var cred = new MelhorEnvioCredential(
            protector.Protect("AT_OLD"), protector.Protect("RT_OLD"), "Bearer",
            accessTokenExpiresAt: Now.AddDays(1), refreshTokenExpiresAt: Now.AddDays(40),
            scope: "s", sandbox: true, now: Now.AddDays(-1));
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(cred);

        var token = await svc.GetValidAccessTokenAsync(CancellationToken.None);

        token.Should().Be("AT2");
        handler.Calls.Should().Be(1);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetValidAccessToken_FreshToken_DoesNotCallProvider()
    {
        var (svc, repo, _, protector, handler) = Build();
        var cred = new MelhorEnvioCredential(
            protector.Protect("AT_FRESH"), protector.Protect("RT"), "Bearer",
            accessTokenExpiresAt: Now.AddDays(20), refreshTokenExpiresAt: Now.AddDays(40),
            scope: "s", sandbox: true, now: Now);
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(cred);

        var token = await svc.GetValidAccessTokenAsync(CancellationToken.None);

        token.Should().Be("AT_FRESH");
        handler.Calls.Should().Be(0); // sem refresh
    }

    [Fact]
    public async Task GetStatus_NotConnected_ReturnsDisconnected()
    {
        var (svc, repo, _, _, _) = Build();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((MelhorEnvioCredential?)null);

        var status = await svc.GetStatusAsync(CancellationToken.None);

        status.Connected.Should().BeFalse();
        status.Sandbox.Should().BeTrue();
    }

    [Fact]
    public async Task Disconnect_WhenConnected_RemovesCredential()
    {
        var (svc, repo, uow, protector, _) = Build();
        var cred = new MelhorEnvioCredential(
            protector.Protect("AT"), protector.Protect("RT"), "Bearer",
            Now.AddDays(20), Now.AddDays(40), "s", true, Now);
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(cred);

        await svc.DisconnectAsync(CancellationToken.None);

        repo.Received(1).Remove(cred);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
