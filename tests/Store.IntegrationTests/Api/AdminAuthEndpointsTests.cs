using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Store.Domain.Admin;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AdminAuthEndpointsTests : IntegrationTestBase
{
    public AdminAuthEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task Login_ActiveAdmin_ReturnsTokenAndRole()
    {
        var (_, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Finance, password: "Secret123!");

        var response = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "Secret123!" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await response.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
        session!.Token.Should().NotBeNullOrWhiteSpace();
        session.Role.Should().Be("Finance");
        session.MustChangePassword.Should().BeFalse();
    }

    [Fact]
    public async Task Login_InactiveAdmin_WithCorrectPassword_Returns403_AccountInactive()
    {
        var (_, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Support, active: false);

        var response = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "Secret123!" });

        // Senha correta + conta inativa => 403 com motivo claro (não 401 genérico).
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var problem = await response.Content.ReadFromJsonAsync<InactiveProblem>(JsonOptions);
        problem!.Code.Should().Be("account_inactive");
    }

    [Fact]
    public async Task Login_InactiveAdmin_WithWrongPassword_Returns401()
    {
        var (_, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Support, active: false);

        var response = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "wrong-password" });

        // Senha errada não revela que a conta existe/está inativa (anti-enumeração).
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var (_, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Support);

        var response = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "wrong-password" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = "ghost@example.com", Password = "Secret123!" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_AfterLogin_ReturnsIdentity()
    {
        var (_, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Logistics);
        var token = await LoginAsync(email, "Secret123!");
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await Client.GetAsync("/api/admin/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await response.Content.ReadFromJsonAsync<AdminMe>(JsonOptions);
        me!.Email.Should().Be(email);
        me.Role.Should().Be("Logistics");
    }

    [Fact]
    public async Task CustomerToken_CannotAccessAdminMe()
    {
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.CustomerToken(Guid.NewGuid()));

        var response = await Client.GetAsync("/api/admin/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---- Fluxo de troca de senha obrigatória (senha temporária) ------------

    [Fact]
    public async Task MustChangePassword_BlocksOtherEndpoints_UntilChanged()
    {
        var (_, email) = await AdminSeeder.SeedAsync(
            Factory, AdminRole.Administrator, password: "TempPass1!", mustChange: true);

        // Login funciona e sinaliza a troca pendente.
        var loginResponse = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "TempPass1!" });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await loginResponse.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
        session!.MustChangePassword.Should().BeTrue();

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);

        // Enquanto pendente, qualquer endpoint admin é bloqueado (exceto change-password/me).
        var blocked = await Client.GetAsync("/api/admin/users");
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Troca a senha → sessão nova sem o flag.
        var changeResponse = await Client.PostAsJsonAsync(
            "/api/admin/auth/change-password",
            new { CurrentPassword = "TempPass1!", NewPassword = "BrandNew1!", ConfirmPassword = "BrandNew1!" });
        changeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var newSession = await changeResponse.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
        newSession!.MustChangePassword.Should().BeFalse();

        // Com o token novo, o acesso é liberado.
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newSession.Token);
        var allowed = await Client.GetAsync("/api/admin/users");
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);

        // E a nova senha realmente vale.
        var reloginResponse = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = "BrandNew1!" });
        reloginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        Client.DefaultRequestHeaders.Authorization = null;
        try
        {
            var response = await Client.PostAsJsonAsync(
                "/api/admin/auth/login", new { Email = email, Password = password });
            response.EnsureSuccessStatusCode();
            var session = await response.Content.ReadFromJsonAsync<AdminSession>(JsonOptions);
            return session!.Token;
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    private sealed record AdminSession(string Token, string Role, string RoleLabel, bool MustChangePassword);
    private sealed record AdminMe(string Email, string Role, string RoleLabel, bool MustChangePassword);
    private sealed record InactiveProblem(string Title, string Detail, string Code);
}
