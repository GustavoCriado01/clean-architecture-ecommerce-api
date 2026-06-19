using NSubstitute;
using Store.Application.Admin.Commands;
using Store.Application.Admin.Dtos;
using Store.Application.Coupons.Commands;
using Store.Domain.Admin;
using Store.Domain.Auditing;
using Store.Domain.Coupons;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Application.Auditing;

public sealed class AuditInstrumentationTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    private readonly List<AdminAuditLog> _logs = new();

    public AuditInstrumentationTests()
    {
        _host.AdminAuditLogs.When(r => r.Add(Arg.Any<AdminAuditLog>()))
            .Do(ci => _logs.Add(ci.Arg<AdminAuditLog>()));
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateCoupon_LogsCouponCreated()
    {
        _host.Coupons.ExistsByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        await _host.CommandHandler<CreateCouponCommand, Guid>()
            .HandleAsync(new CreateCouponCommand("PROMO10", CouponType.Percentage, 10m), default);

        _logs.Should().ContainSingle(l => l.Action == AdminAuditAction.CouponCreated);
        _logs.Single().EntityType.Should().Be(AuditedEntityType.Coupon);
    }

    [Fact]
    public async Task CreateAdminUser_LogsAdminUserCreated_WithoutTemporaryPassword()
    {
        _host.AdminUsers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await _host.CommandHandler<CreateAdminUserCommand, AdminUserCreatedDto>()
            .HandleAsync(new CreateAdminUserCommand("Nova Pessoa", "nova@store.com", AdminRole.Support), default);

        var log = _logs.Should().ContainSingle(l => l.Action == AdminAuditAction.AdminUserCreated).Subject;
        log.EntityType.Should().Be(AuditedEntityType.AdminUser);
        // A senha temporária jamais aparece na trilha.
        (log.AfterJson ?? "").Should().NotContain(result.TemporaryPassword);
    }

    [Fact]
    public async Task UpdateAdminUser_RoleChange_LogsUpdatedAndRoleChanged()
    {
        var admin = new AdminUser("Ana", new Email("ana@store.com"), AdminRole.Support);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        await _host.CommandHandler<UpdateAdminUserCommand>()
            .HandleAsync(new UpdateAdminUserCommand(admin.Id, "Ana", "ana@store.com", AdminRole.Finance), default);

        _logs.Should().Contain(l => l.Action == AdminAuditAction.AdminUserUpdated);
        _logs.Should().Contain(l => l.Action == AdminAuditAction.AdminUserRoleChanged);
    }

    [Fact]
    public async Task UpdateAdminUser_SameRole_DoesNotLogRoleChanged()
    {
        var admin = new AdminUser("Ana", new Email("ana@store.com"), AdminRole.Support);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        await _host.CommandHandler<UpdateAdminUserCommand>()
            .HandleAsync(new UpdateAdminUserCommand(admin.Id, "Ana Maria", "ana@store.com", AdminRole.Support), default);

        _logs.Should().Contain(l => l.Action == AdminAuditAction.AdminUserUpdated);
        _logs.Should().NotContain(l => l.Action == AdminAuditAction.AdminUserRoleChanged);
    }
}
