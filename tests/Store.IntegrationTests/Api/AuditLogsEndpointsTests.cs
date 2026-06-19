using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class AuditLogsEndpointsTests : IntegrationTestBase
{
    public AuditLogsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private void AsAuditor() =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.AuditorToken());

    private void AsStaff(string role) =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.StaffToken(role));

    // ---- Autorização -------------------------------------------------------

    [Fact]
    public async Task Auditor_CanListAuditLogs()
    {
        AsAuditor();
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Administrator_CannotListAuditLogs_Returns403()
    {
        // Segregação de funções: nem o Administrator vê a auditoria por padrão.
        AsAdmin();
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("Support")]
    [InlineData("Finance")]
    [InlineData("Logistics")]
    public async Task NonAuditorRoles_CannotListAuditLogs_Returns403(string role)
    {
        AsStaff(role);
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Anonymous_CannotListAuditLogs_Returns401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Customer_CannotListAuditLogs_Returns403()
    {
        AsCustomer(Guid.NewGuid());
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AuditLogs_HasNoWriteEndpoints()
    {
        AsAuditor();
        (await Client.PostAsync("/api/admin/audit-logs", content: null)).StatusCode
            .Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        (await Client.DeleteAsync($"/api/admin/audit-logs/{Guid.NewGuid()}")).StatusCode
            .Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    // ---- Registro real ao executar ações administrativas -------------------

    [Fact]
    public async Task AdminAction_CreatesAuditLog_VisibleToAuditor()
    {
        // 1) Um Administrator cria uma categoria → deve gerar um log de auditoria.
        var slug = UniqueSlug("audit");
        await CreateCategoryAsAdminAsync(slug);

        // 2) O Auditor enxerga o evento na trilha.
        AsAuditor();
        var response = await Client.GetAsync("/api/admin/audit-logs?action=CategoryCreated&pageSize=100");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<AuditPage>(JsonOptions);
        page!.Data.Should().Contain(l =>
            l.Action == "CategoryCreated" &&
            l.EntityType == "Category" &&
            l.Description.Contains(slug));
    }

    [Fact]
    public async Task Filters_ByAction_OnlyReturnMatchingEntries()
    {
        await CreateCategoryAsAdminAsync(UniqueSlug("audit-f"));

        AsAuditor();
        var response = await Client.GetAsync("/api/admin/audit-logs?action=PaymentRefunded");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<AuditPage>(JsonOptions);
        // O filtro nunca deixa vazar uma ação diferente (a coleção pode ser vazia).
        page!.Data.Should().NotContain(l => l.Action != "PaymentRefunded");
    }

    [Fact]
    public async Task AuditLog_DoesNotPersistSensitiveData()
    {
        // Cria um usuário admin (gera senha temporária) → o log não pode conter a senha.
        AsAdmin();
        var email = UniqueEmail("audit-admin");
        var createResponse = await Client.PostAsJsonAsync(
            "/api/admin/users", new { Name = "Pessoa Auditada", Email = email, Role = "Support" });
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<AdminCreated>(JsonOptions);

        AsAuditor();
        var response = await Client.GetAsync("/api/admin/audit-logs?action=AdminUserCreated&pageSize=100");
        var raw = await response.Content.ReadAsStringAsync();
        raw.ToLowerInvariant().Should().NotContain("passwordhash");
        raw.Should().NotContain(created!.TemporaryPassword);
    }

    private sealed record AuditPage(List<AuditRow> Data, int Page, int PageSize, long Total, int TotalPages);
    private sealed record AuditRow(
        Guid Id, string AdminUserName, string AdminRole, string Action, string EntityType,
        string? EntityId, string? EntityDisplayName, string Description);
    private sealed record AdminCreated(AdminCreatedUser User, string TemporaryPassword);
    private sealed record AdminCreatedUser(Guid Id, string Email);
}
