using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class ResendEmailProviderTests
{
    private const string ApiKey = "re_test_SUPER_SECRET_KEY_123";

    private static (ResendEmailProvider Provider, CapturingHandler Handler, ListLogger<ResendEmailProvider> Logger) Build(
        HttpResponseMessage response)
    {
        var handler = new CapturingHandler(response);
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.resend.com/"),
        };
        // A API Key vive no header do HttpClient (configurado na DI), nunca no provider.
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiKey);

        var options = Options.Create(new EmailOptions
        {
            Provider = EmailOptions.ResendProvider,
            FromName = "Sua Loja",
            FromEmail = "noreply@sualoja.com.br",
            Resend = new EmailResendOptions { ApiKey = ApiKey, BaseUrl = "https://api.resend.com" },
        });

        var logger = new ListLogger<ResendEmailProvider>();
        var resilience = new Store.UnitTests.Application._Infra.PassthroughResilienceExecutor();
        return (new ResendEmailProvider(http, options, resilience, logger), handler, logger);
    }

    [Fact]
    public async Task SendAsync_BuildsExpectedPayload_AndParsesId()
    {
        var ok = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"abc-123\"}"),
        };
        var (provider, handler, _) = Build(ok);

        var result = await provider.SendAsync(
            new EmailMessage("cliente@email.com", "Bem-vindo", "<h1>Oi</h1>", "Oi"),
            CancellationToken.None);

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("abc-123");

        handler.RequestUri!.ToString().Should().Be("https://api.resend.com/emails");
        var body = JsonSerializer.Deserialize<JsonElement>(handler.RequestBody!);
        body.GetProperty("from").GetString().Should().Be("Sua Loja <noreply@sualoja.com.br>");
        body.GetProperty("to")[0].GetString().Should().Be("cliente@email.com");
        body.GetProperty("subject").GetString().Should().Be("Bem-vindo");
        body.GetProperty("html").GetString().Should().Be("<h1>Oi</h1>");
        body.GetProperty("text").GetString().Should().Be("Oi");
    }

    [Fact]
    public async Task SendAsync_NeverLogsApiKey()
    {
        var ok = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"id\":\"abc-123\"}"),
        };
        var (provider, _, logger) = Build(ok);

        await provider.SendAsync(
            new EmailMessage("cliente@email.com", "S", "<p>x</p>", "x"),
            CancellationToken.None);

        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().NotContain(m => m.Contains(ApiKey));
    }

    [Fact]
    public async Task SendAsync_4xx_IsPermanentFailure_NoRetry()
    {
        var bad = new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent("{\"message\":\"invalid from\"}"),
        };
        var (provider, _, _) = Build(bad);

        var result = await provider.SendAsync(
            new EmailMessage("x@y.com", "S", "<p>x</p>", null),
            CancellationToken.None);

        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_5xx_IsTransient_Retryable()
    {
        var err = new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("boom"),
        };
        var (provider, _, _) = Build(err);

        var result = await provider.SendAsync(
            new EmailMessage("x@y.com", "S", "<p>x</p>", null),
            CancellationToken.None);

        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeTrue();
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        public Uri? RequestUri { get; private set; }
        public string? RequestBody { get; private set; }

        public CapturingHandler(HttpResponseMessage response) => _response = response;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return _response;
        }
    }
}

internal sealed class ListLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
}
