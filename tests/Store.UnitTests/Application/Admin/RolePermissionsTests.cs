using Store.Application.Admin.Authorization;
using Store.Domain.Admin;

namespace Store.UnitTests.Application.Admin;

public sealed class RolePermissionsTests
{
    [Fact]
    public void Administrator_HasEveryPermission_ExceptViewAuditLog()
    {
        // Segregação de funções (ADR-031): a trilha de auditoria é exclusiva do Auditor.
        var expected = Enum.GetValues<Permission>().Where(p => p != Permission.ViewAuditLog);
        RolePermissions.For(AdminRole.Administrator).Should().BeEquivalentTo(expected);
        RolePermissions.Has(AdminRole.Administrator, Permission.ViewAuditLog).Should().BeFalse();
    }

    [Theory]
    [InlineData(AdminRole.Support)]
    [InlineData(AdminRole.Finance)]
    [InlineData(AdminRole.Logistics)]
    public void NonAdminRoles_AreNotEmpty_AndCannotManageAdminUsers(AdminRole role)
    {
        var perms = RolePermissions.For(role);
        perms.Should().NotBeEmpty();
        perms.Should().NotContain(Permission.ManageAdminUsers);
        perms.Should().NotContain(Permission.ManageSettings);
        perms.Should().NotContain(Permission.ManageEmailTemplates);
    }

    [Fact]
    public void Auditor_OnlyHasViewAuditLog()
    {
        // ADR-045 — Auditor enxerga (somente leitura) a trilha de auditoria e LGPD.
        // Controles operacionais (Feature Flags) ficam restritos ao Administrator.
        RolePermissions.For(AdminRole.Auditor).Should()
            .BeEquivalentTo(new[] { Permission.ViewAuditLog, Permission.ViewDataPrivacy });
    }

    [Fact]
    public void OnlyAdministrator_HasViewFeatureFlags()
    {
        RolePermissions.Has(AdminRole.Administrator, Permission.ViewFeatureFlags).Should().BeTrue();
        RolePermissions.Has(AdminRole.Auditor, Permission.ViewFeatureFlags).Should().BeFalse();
        RolePermissions.Has(AdminRole.Support, Permission.ViewFeatureFlags).Should().BeFalse();
        RolePermissions.Has(AdminRole.Finance, Permission.ViewFeatureFlags).Should().BeFalse();
        RolePermissions.Has(AdminRole.Logistics, Permission.ViewFeatureFlags).Should().BeFalse();
    }

    [Fact]
    public void OnlyAuditor_HasViewAuditLog()
    {
        RolePermissions.Has(AdminRole.Auditor, Permission.ViewAuditLog).Should().BeTrue();
        RolePermissions.Has(AdminRole.Administrator, Permission.ViewAuditLog).Should().BeFalse();
        RolePermissions.Has(AdminRole.Support, Permission.ViewAuditLog).Should().BeFalse();
        RolePermissions.Has(AdminRole.Finance, Permission.ViewAuditLog).Should().BeFalse();
        RolePermissions.Has(AdminRole.Logistics, Permission.ViewAuditLog).Should().BeFalse();
    }

    [Fact]
    public void Auditor_HasNoOperationalPermissions()
    {
        var auditor = RolePermissions.For(AdminRole.Auditor);
        auditor.Should().NotContain(Permission.ManageProducts);
        auditor.Should().NotContain(Permission.ManagePayments);
        auditor.Should().NotContain(Permission.ManageOrderFulfillment);
        auditor.Should().NotContain(Permission.ManageAdminUsers);
        auditor.Should().NotContain(Permission.ViewDashboard);
    }

    [Fact]
    public void Support_CanManageCustomers_ButNotPayments()
    {
        RolePermissions.Has(AdminRole.Support, Permission.ManageCustomers).Should().BeTrue();
        RolePermissions.Has(AdminRole.Support, Permission.ViewOrders).Should().BeTrue();
        RolePermissions.Has(AdminRole.Support, Permission.ManagePayments).Should().BeFalse();
        RolePermissions.Has(AdminRole.Support, Permission.ManageProducts).Should().BeFalse();
    }

    [Fact]
    public void Finance_CanManagePaymentsAndInvoices_ButNotProducts()
    {
        RolePermissions.Has(AdminRole.Finance, Permission.ManagePayments).Should().BeTrue();
        RolePermissions.Has(AdminRole.Finance, Permission.ManageInvoices).Should().BeTrue();
        RolePermissions.Has(AdminRole.Finance, Permission.ManageProducts).Should().BeFalse();
        RolePermissions.Has(AdminRole.Finance, Permission.ManageInventory).Should().BeFalse();
    }

    [Fact]
    public void Logistics_CanManageInventoryAndFulfillment_ButNotPayments()
    {
        RolePermissions.Has(AdminRole.Logistics, Permission.ManageInventory).Should().BeTrue();
        RolePermissions.Has(AdminRole.Logistics, Permission.ManageOrderFulfillment).Should().BeTrue();
        RolePermissions.Has(AdminRole.Logistics, Permission.ViewProducts).Should().BeTrue();
        RolePermissions.Has(AdminRole.Logistics, Permission.ManagePayments).Should().BeFalse();
        RolePermissions.Has(AdminRole.Logistics, Permission.ManageProducts).Should().BeFalse();
    }

    [Fact]
    public void OnlyAdministrator_CanManageAdminUsers()
    {
        RolePermissions.Has(AdminRole.Administrator, Permission.ManageAdminUsers).Should().BeTrue();
        RolePermissions.Has(AdminRole.Support, Permission.ManageAdminUsers).Should().BeFalse();
        RolePermissions.Has(AdminRole.Finance, Permission.ManageAdminUsers).Should().BeFalse();
        RolePermissions.Has(AdminRole.Logistics, Permission.ManageAdminUsers).Should().BeFalse();
    }
}
