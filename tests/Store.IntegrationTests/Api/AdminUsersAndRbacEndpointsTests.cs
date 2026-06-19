using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Store.Domain.Admin;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AdminUsersAndRbacEndpointsTests : IntegrationTestBase
{
    public AdminUsersAndRbacEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private void AsStaff(string adminRole) =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.StaffToken(adminRole));

    // ---- CRUD de usuários admin -------------------------------------------

    [Fact]
    public async Task Administrator_CanCreateAdminUser_ReturnsTempPassword_NoHash()
    {
        AsAdmin();
        var email = UniqueEmail("newadmin");

        var response = await Client.PostAsJsonAsync(
            "/api/admin/users", new { Name = "Pessoa Nova", Email = email, Role = "Support" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var raw = await response.Content.ReadAsStringAsync();
        raw.ToLowerInvariant().Should().NotContain("passwordhash");

        var created = await response.Content.ReadFromJsonAsync<AdminUserCreated>(JsonOptions);
        created!.TemporaryPassword.Should().NotBeNullOrWhiteSpace();
        created.User.Role.Should().Be("Support");
        created.User.MustChangePassword.Should().BeTrue();

        // A senha temporária gerada realmente loga.
        Client.DefaultRequestHeaders.Authorization = null;
        var login = await Client.PostAsJsonAsync(
            "/api/admin/auth/login", new { Email = email, Password = created.TemporaryPassword });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task List_ReturnsCreatedAdmins_WithoutHash()
    {
        await AdminSeeder.SeedAsync(Factory, AdminRole.Finance);
        AsAdmin();

        var response = await Client.GetAsync("/api/admin/users");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync();
        raw.ToLowerInvariant().Should().NotContain("passwordhash");
        var users = await response.Content.ReadFromJsonAsync<List<AdminUserView>>(JsonOptions);
        users!.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Support_CannotCreateAdminUser_Returns403()
    {
        AsStaff("Support");

        var response = await Client.PostAsJsonAsync(
            "/api/admin/users", new { Name = "Pessoa Nova", Email = UniqueEmail(), Role = "Finance" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Customer_CannotListAdminUsers_Returns403()
    {
        AsCustomer(Guid.NewGuid());

        var response = await Client.GetAsync("/api/admin/users");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Anonymous_CannotListAdminUsers_Returns401()
    {
        Anonymous();

        var response = await Client.GetAsync("/api/admin/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_InvalidRole_Returns400()
    {
        AsAdmin();

        var response = await Client.PostAsJsonAsync(
            "/api/admin/users", new { Name = "Pessoa Nova", Email = UniqueEmail(), Role = "Wizard" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ResetPassword_ReturnsTempPassword()
    {
        var (id, _) = await AdminSeeder.SeedAsync(Factory, AdminRole.Support);
        AsAdmin();

        var response = await Client.PostAsync($"/api/admin/users/{id}/reset-password", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.Content.ReadFromJsonAsync<PasswordReset>(JsonOptions);
        dto!.TemporaryPassword.Should().NotBeNullOrWhiteSpace();
    }

    // ---- Regra do último Administrador ativo ------------------------------

    [Fact]
    public async Task Deactivate_LastActiveAdministrator_Returns409()
    {
        await AdminSeeder.ClearAsync(Factory);
        var (id, _) = await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator);
        AsAdmin();

        var response = await Client.PatchAsync($"/api/admin/users/{id}/deactivate", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Deactivate_Administrator_WhenAnotherExists_Returns204()
    {
        await AdminSeeder.ClearAsync(Factory);
        var (id, _) = await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator);
        await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator);
        AsAdmin();

        var response = await Client.PatchAsync($"/api/admin/users/{id}/deactivate", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Update_DemotingLastAdministrator_Returns409()
    {
        await AdminSeeder.ClearAsync(Factory);
        var (id, email) = await AdminSeeder.SeedAsync(Factory, AdminRole.Administrator);
        AsAdmin();

        var response = await Client.PutAsJsonAsync(
            $"/api/admin/users/{id}",
            new { Name = "Admin Renomeado", Email = email, Role = "Finance" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ---- Matriz RBAC (amostra por perfil) ---------------------------------

    [Theory]
    [InlineData("Logistics", "/api/dashboard", HttpStatusCode.OK)]
    [InlineData("Logistics", "/api/inventory-movements", HttpStatusCode.OK)]
    [InlineData("Logistics", "/api/payments", HttpStatusCode.Forbidden)]
    [InlineData("Logistics", "/api/customers", HttpStatusCode.Forbidden)]
    [InlineData("Finance", "/api/payments", HttpStatusCode.OK)]
    [InlineData("Finance", "/api/coupons", HttpStatusCode.OK)]
    [InlineData("Finance", "/api/inventory-movements", HttpStatusCode.Forbidden)]
    [InlineData("Support", "/api/customers", HttpStatusCode.OK)]
    [InlineData("Support", "/api/dashboard", HttpStatusCode.OK)]
    [InlineData("Support", "/api/coupons", HttpStatusCode.Forbidden)]
    public async Task Rbac_GetEndpoints_RespectMatrix(string role, string path, HttpStatusCode expected)
    {
        AsStaff(role);

        var response = await Client.GetAsync(path);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task Logistics_CannotCreateProduct_Returns403()
    {
        AsStaff("Logistics");

        var response = await Client.PostAsJsonAsync(
            "/api/products",
            new { Name = "X", Description = "d", Sku = UniqueSku(), Price = 10m, Currency = "BRL", Stock = 1, CategoryId = Guid.NewGuid() });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Finance_CannotCreateCoupon_Returns403()
    {
        AsStaff("Finance");

        var response = await Client.PostAsJsonAsync(
            "/api/coupons",
            new { Code = "X10", Type = "Percentage", Value = 10m });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Customer_CannotAccessDashboard_Returns403()
    {
        AsCustomer(Guid.NewGuid());

        var response = await Client.GetAsync("/api/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Roles_ListedForAdministrator_BlockedForSupport()
    {
        AsAdmin();
        var ok = await Client.GetAsync("/api/admin/roles");
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        var roles = await ok.Content.ReadFromJsonAsync<List<RoleView>>(JsonOptions);
        roles!.Should().HaveCount(5); // Administrator, Support, Finance, Logistics, Auditor

        AsStaff("Support");
        var forbidden = await Client.GetAsync("/api/admin/roles");
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private sealed record AdminUserCreated(AdminUserView User, string TemporaryPassword);
    private sealed record AdminUserView(
        Guid Id, string Name, string Email, string Role, string RoleLabel, bool IsActive, bool MustChangePassword);
    private sealed record PasswordReset(Guid Id, string TemporaryPassword);
    private sealed record RoleView(string Value, string Label, string Description);
}
