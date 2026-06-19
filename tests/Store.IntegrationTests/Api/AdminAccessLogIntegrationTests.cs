using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Domain.Admin;
using Store.Infrastructure.Persistence;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Log de acesso administrativo: login falho/sucesso e 401/403 em rotas
/// <c>/api/admin/*</c> geram <see cref="AdminAccessLog"/> com e-mail mascarado.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminAccessLogIntegrationTests : IntegrationTestBase
{
    public AdminAccessLogIntegrationTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<List<AdminAccessLog>> AccessLogsAsync(AdminAccessEvent @event)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        return await db.AdminAccessLogs
            .Where(l => l.Event == @event)
            .OrderByDescending(l => l.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
    }

    [Fact]
    public async Task FailedAdminLogin_LogsLoginFailed_WithMaskedEmail()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/admin/auth/login",
            new { Email = "ghost@example.com", Password = "whatever-wrong" });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var logs = await AccessLogsAsync(AdminAccessEvent.LoginFailed);
        logs.Should().NotBeEmpty();
        logs[0].EmailAttempted.Should().Be("g***@example.com");
    }

    [Fact]
    public async Task UnauthenticatedAdminRoute_Logs401()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var logs = await AccessLogsAsync(AdminAccessEvent.Unauthenticated);
        logs.Should().Contain(l => l.Path != null && l.Path.Contains("/api/admin/audit-logs"));
    }

    [Fact]
    public async Task ForbiddenAdminRoute_Logs403()
    {
        // Administrator NÃO tem ViewAuditLog (segregação) → 403 na trilha.
        AsAdmin();
        var response = await Client.GetAsync("/api/admin/audit-logs");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var logs = await AccessLogsAsync(AdminAccessEvent.AccessDenied);
        logs.Should().Contain(l => l.Path != null && l.Path.Contains("/api/admin/audit-logs"));
    }

    [Fact]
    public async Task AccessLogsEndpoint_RequiresViewAuditLog()
    {
        // Auditor acessa; Administrator é barrado.
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.AuditorToken());
        (await Client.GetAsync("/api/admin/access-logs")).StatusCode.Should().Be(HttpStatusCode.OK);

        AsAdmin();
        (await Client.GetAsync("/api/admin/access-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
