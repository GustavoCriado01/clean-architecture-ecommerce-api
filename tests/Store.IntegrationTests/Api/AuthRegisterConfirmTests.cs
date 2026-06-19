using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Persistence;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AuthRegisterConfirmTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public AuthRegisterConfirmTests(PostgresFixture postgres) => _postgres = postgres;

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(_postgres);
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return _factory.DisposeAsync().AsTask();
    }

    private static string UniqueEmail(string prefix = "user") =>
        $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Register_ReturnsCreated_WithoutToken_AndPersistsConfirmationCode()
    {
        var email = UniqueEmail("reg");
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Ana",
            Email = email,
            Phone = "11999999999",
            Password = "Senha123!",
            ConfirmPassword = "Senha123!",
            AcceptedTerms = true,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();
        body!.EmailConfirmationRequired.Should().BeTrue();
        body.UserId.Should().NotBeEmpty();

        // O código fica no banco — verificamos que veio preenchido e que o
        // customer ainda não está confirmado.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var emailVo = new Email(email);
        var saved = await db.Customers.SingleAsync(c => c.Email == emailVo);
        saved.EmailConfirmationCode.Should().NotBeNullOrEmpty();
        saved.EmailConfirmedAt.Should().BeNull();
    }

    [Fact]
    public async Task Register_WeakPassword_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Ana",
            Email = UniqueEmail("weak"),
            Phone = "11999999999",
            Password = "abc",
            ConfirmPassword = "abc",
            AcceptedTerms = true,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_BeforeConfirm_Succeeds_NotPurchaseBlocked()
    {
        // HOTFIX — login não é mais bloqueado por falta de confirmação. Conta
        // recém-criada entra normalmente; o DTO sinaliza o estado.
        var email = UniqueEmail("noconfirm");
        await Register(email);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = "Senha123!",
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        body.GetProperty("emailConfirmed").GetBoolean().Should().BeFalse();
        body.GetProperty("purchaseBlocked").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Confirm_WithRightCode_ReturnsTokenAndAllowsLogin()
    {
        var email = UniqueEmail("flow");
        await Register(email);
        var code = await ReadCodeAsync(email);

        var confirmResponse = await _client.PostAsJsonAsync("/api/auth/confirm-email", new
        {
            Email = email,
            Code = code,
        });
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await confirmResponse.Content.ReadFromJsonAsync<AuthSessionBody>();
        session!.Token.Should().NotBeNullOrEmpty();

        // Now login works directly.
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = "Senha123!",
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Confirm_WithWrongCode_Returns400()
    {
        var email = UniqueEmail("wrongcode");
        await Register(email);

        var response = await _client.PostAsJsonAsync("/api/auth/confirm-email", new
        {
            Email = email,
            Code = "000000",
        });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DevConfirmEmail_ConfirmsWithoutCode_AndReturnsToken()
    {
        var email = UniqueEmail("dev-confirm");
        await Register(email);

        var response = await _client.PostAsJsonAsync(
            "/api/auth/dev-confirm-email", new { Email = email });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var session = await response.Content.ReadFromJsonAsync<AuthSessionBody>();
        session!.Token.Should().NotBeNullOrEmpty();
        session.Email.Should().Be(email);

        // Login subsequente passa sem precisar de código.
        var login = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = "Senha123!",
        });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DevConfirmEmail_UnknownEmail_Returns404()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/dev-confirm-email", new { Email = UniqueEmail("ghost") });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ResendConfirmation_ImmediatelyAfterRegister_HitsCooldown_429()
    {
        // O cadastro já enviou um código; um reenvio imediato cai no cooldown
        // (1 a cada 2 minutos) e retorna 429.
        var email = UniqueEmail("resend");
        await Register(email);

        var response = await _client.PostAsJsonAsync(
            "/api/auth/resend-confirmation-code", new { Email = email });
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // Unknown e-mails seguem recebendo 204 (silencioso, anti-enumeration).
        var ghostResponse = await _client.PostAsJsonAsync(
            "/api/auth/resend-confirmation-code", new { Email = UniqueEmail("ghost") });
        ghostResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task Register(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Cliente Teste",
            Email = email,
            Phone = "11999999999",
            Password = "Senha123!",
            ConfirmPassword = "Senha123!",
            AcceptedTerms = true,
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> ReadCodeAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var emailVo = new Email(email);
        var saved = await db.Customers.AsNoTracking().SingleAsync(c => c.Email == emailVo);
        return saved.EmailConfirmationCode!;
    }

    private sealed record RegisterResponse(Guid UserId, string Email, bool EmailConfirmationRequired);

    private sealed record AuthSessionBody(string Token, DateTime ExpiresAt, Guid UserId, string Email, string Role, string Name);

    private sealed record EmailNotConfirmedProblem(string Code);
}
