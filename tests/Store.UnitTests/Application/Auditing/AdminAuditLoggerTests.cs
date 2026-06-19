using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Store.Application.Abstractions.Auditing;
using Store.Domain.Admin;
using Store.Domain.Auditing;

namespace Store.UnitTests.Application.Auditing;

public sealed class AdminAuditLoggerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private IAdminAuditLogger Logger() => _host.Resolve<IAdminAuditLogger>();

    [Fact]
    public async Task LogAsync_AdminActor_AddsLogWithSnapshots()
    {
        AdminAuditLog? captured = null;
        _host.AdminAuditLogs.When(r => r.Add(Arg.Any<AdminAuditLog>())).Do(ci => captured = ci.Arg<AdminAuditLog>());

        await Logger().LogAsync(
            AdminAuditAction.ProductUpdated, AuditedEntityType.Product, "p1", "Camiseta",
            "Produto \"Camiseta\" atualizado.");

        captured.Should().NotBeNull();
        captured!.Action.Should().Be(AdminAuditAction.ProductUpdated);
        captured.AdminRoleSnapshot.Should().Be(AdminRole.Administrator);
        captured.AdminUserNameSnapshot.Should().Be("Test Admin");
    }

    [Fact]
    public async Task LogAsync_NonAdminActor_IsNoOp()
    {
        _host.AdminAuditContext.IsAdmin.Returns(false);

        await Logger().LogAsync(
            AdminAuditAction.OrderCancelled, AuditedEntityType.Order, "o1", "#1", "Pedido cancelado.");

        _host.AdminAuditLogs.DidNotReceive().Add(Arg.Any<AdminAuditLog>());
    }

    [Fact]
    public async Task LogAsync_RedactsSensitiveKeys_InJson()
    {
        AdminAuditLog? captured = null;
        _host.AdminAuditLogs.When(r => r.Add(Arg.Any<AdminAuditLog>())).Do(ci => captured = ci.Arg<AdminAuditLog>());

        await Logger().LogAsync(
            AdminAuditAction.AdminUserUpdated, AuditedEntityType.AdminUser, "a1", "Ana",
            "Usuário atualizado.",
            after: new { Name = "Ana", Password = "Secret123!", Token = "abc", Nested = new { ApiKey = "k", Ok = "value" } });

        captured!.AfterJson.Should().NotContain("Secret123!");
        captured.AfterJson.Should().NotContain("abc");
        captured.AfterJson.Should().NotContain("\"k\"");
        captured.AfterJson.Should().Contain("***");
        captured.AfterJson.Should().Contain("Ana");
        captured.AfterJson.Should().Contain("value");
    }
}
