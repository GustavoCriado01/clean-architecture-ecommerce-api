using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Abstractions.Persistence;
using Store.Domain.ValueObjects;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AuthPasswordResetTests : IntegrationTestBase
{
    public AuthPasswordResetTests(PostgresFixture postgres) : base(postgres) { }

    // BUGFIX SPRINT — forgot-password sempre devolve 200 + mensagem neutra.
    [Fact]
    public async Task ForgotPassword_UnknownEmail_ReturnsNeutral200()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new { Email = UniqueEmail("ghost") });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ToLowerInvariant().Should().Contain("se o e-mail estiver cadastrado");
    }

    [Fact]
    public async Task ForgotPassword_KnownEmail_PersistsResetCode()
    {
        var email = UniqueEmail("reset");
        var customerId = await RegisterCustomerWithPasswordAsync(email, "OldStrong1!");

        Anonymous();
        var response = await Client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new { Email = email });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verifica que o aggregate gravou o token no banco — sem expor pelo wire.
        await using var scope = Factory.Services.CreateAsyncScope();
        var customers = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
        var customer = await customers.GetByEmailAsync(email, default);
        customer.Should().NotBeNull();
        customer!.PasswordResetCode.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ResetPassword_ValidCode_LoginWorksWithNewPassword()
    {
        var email = UniqueEmail("flow");
        await RegisterCustomerWithPasswordAsync(email, "OldStrong1!");

        // Pede o token e lê o valor direto do banco para usar no reset.
        Anonymous();
        (await Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = email }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        string code;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var customers = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
            var customer = await customers.GetByEmailAsync(email, default);
            code = customer!.PasswordResetCode!;
        }

        var reset = await Client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            Email = email,
            Code = code,
            Password = "NewStrong1!",
            ConfirmPassword = "NewStrong1!",
            AcceptedTerms = true,
        });
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Login com a senha antiga deve falhar.
        var oldLogin = await Client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "OldStrong1!" });
        oldLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Login com a nova senha deve passar.
        var newLogin = await Client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = "NewStrong1!" });
        newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ResetPassword_WrongCode_Returns400()
    {
        var email = UniqueEmail("wrong");
        await RegisterCustomerWithPasswordAsync(email, "OldStrong1!");

        Anonymous();
        (await Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = email }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var reset = await Client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            Email = email,
            Code = "000000",
            Password = "NewStrong1!",
            ConfirmPassword = "NewStrong1!",
            AcceptedTerms = true,
        });
        reset.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ResetPassword_WeakPassword_Returns400()
    {
        var email = UniqueEmail("weak");
        await RegisterCustomerWithPasswordAsync(email, "OldStrong1!");

        Anonymous();
        (await Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = email }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        string code;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var customers = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
            code = (await customers.GetByEmailAsync(email, default))!.PasswordResetCode!;
        }

        var reset = await Client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            Email = email,
            Code = code,
            Password = "weak",
            ConfirmPassword = "weak",
            AcceptedTerms = true,
        });
        reset.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<Guid> RegisterCustomerWithPasswordAsync(string email, string password)
    {
        Anonymous();
        var register = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Cliente Teste",
            Email = email,
            Phone = "11999999999",
            Password = password,
            ConfirmPassword = password,
            AcceptedTerms = true,
        });
        register.EnsureSuccessStatusCode();
        var payload = await register.Content.ReadFromJsonAsync<RegisterEnvelope>(JsonOptions);
        var id = payload!.UserId;

        // Confirma o e-mail via dev endpoint (já existente).
        var dev = await Client.PostAsJsonAsync("/api/auth/dev-confirm-email", new { Email = email });
        dev.EnsureSuccessStatusCode();
        return id;
    }

    private sealed record RegisterEnvelope(Guid UserId, string Email, bool EmailConfirmationRequired);
}
