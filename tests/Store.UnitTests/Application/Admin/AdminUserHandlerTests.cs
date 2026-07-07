using FluentValidation;
using NSubstitute;
using Store.Application.Admin.Commands;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Queries;
using Store.Application.Auth.Commands;
using Store.Application.Common;
using Store.Domain.Admin;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Application.Admin;

public sealed class AdminUserHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private static AdminUser Admin(
        AdminRole role = AdminRole.Administrator,
        bool active = true,
        string email = "admin@store.com",
        string? plainPassword = "Secret123!")
    {
        var admin = new AdminUser("Admin User", new Email(email), role);
        if (plainPassword is not null)
            admin.ChangePassword($"hashed:{plainPassword}"); // casa com o fake hasher
        if (!active) admin.Deactivate();
        return admin;
    }

    // ---- AdminLogin --------------------------------------------------------

    [Fact]
    public async Task AdminLogin_ActiveAdmin_Succeeds_AndRegistersLogin()
    {
        var admin = Admin();
        _host.AdminUsers.GetByEmailAsync("admin@store.com", Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _host.CommandHandler<AdminLoginCommand, AuthenticatedAdminDto>()
            .HandleAsync(new AdminLoginCommand("admin@store.com", "Secret123!"), default);

        result.Email.Should().Be("admin@store.com");
        result.Role.Should().Be(AdminRole.Administrator);
        admin.LastLoginAt.Should().Be(ApplicationTestHost.FixedUtcNow);
        // Persiste o admin (RegisterLogin) e o AdminAccessLog (logger) → 2 commits.
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminLogin_InactiveAdmin_WithCorrectPassword_ThrowsInactive()
    {
        // Senha correta + conta inativa => mensagem específica (403 na API).
        var admin = Admin(active: false);
        _host.AdminUsers.GetByEmailAsync("admin@store.com", Arg.Any<CancellationToken>()).Returns(admin);

        var act = () => _host.CommandHandler<AdminLoginCommand, AuthenticatedAdminDto>()
            .HandleAsync(new AdminLoginCommand("admin@store.com", "Secret123!"), default);

        await act.Should().ThrowAsync<InactiveAdminAccountException>();
    }

    [Fact]
    public async Task AdminLogin_WrongPassword_Throws()
    {
        var admin = Admin();
        _host.AdminUsers.GetByEmailAsync("admin@store.com", Arg.Any<CancellationToken>()).Returns(admin);

        var act = () => _host.CommandHandler<AdminLoginCommand, AuthenticatedAdminDto>()
            .HandleAsync(new AdminLoginCommand("admin@store.com", "wrong-pass"), default);

        await act.Should().ThrowAsync<InvalidCredentialsException>();
    }

    [Fact]
    public async Task AdminLogin_UnknownEmail_Throws()
    {
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AdminUser?)null);

        var act = () => _host.CommandHandler<AdminLoginCommand, AuthenticatedAdminDto>()
            .HandleAsync(new AdminLoginCommand("ghost@store.com", "Secret123!"), default);

        await act.Should().ThrowAsync<InvalidCredentialsException>();
    }

    // ---- ChangeAdminPassword ----------------------------------------------

    [Fact]
    public async Task ChangeAdminPassword_Valid_ClearsMustChange()
    {
        var admin = Admin();
        admin.SetTemporaryPassword("hashed:Temp123!"); // simula senha temporária
        _host.CurrentUser.UserId.Returns(admin.Id);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        await _host.CommandHandler<ChangeAdminPasswordCommand>()
            .HandleAsync(new ChangeAdminPasswordCommand("Temp123!", "NewPass1!", "NewPass1!"), default);

        admin.MustChangePassword.Should().BeFalse();
        admin.PasswordHash.Should().Be("hashed:NewPass1!");
    }

    [Fact]
    public async Task ChangeAdminPassword_WrongCurrent_Throws()
    {
        var admin = Admin();
        admin.SetTemporaryPassword("hashed:Temp123!");
        _host.CurrentUser.UserId.Returns(admin.Id);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var act = () => _host.CommandHandler<ChangeAdminPasswordCommand>()
            .HandleAsync(new ChangeAdminPasswordCommand("nope", "NewPass1!", "NewPass1!"), default);

        await act.Should().ThrowAsync<InvalidCredentialsException>();
    }

    [Fact]
    public async Task ChangeAdminPassword_WeakPassword_ThrowsValidation()
    {
        var admin = Admin();
        _host.CurrentUser.UserId.Returns(admin.Id);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var act = () => _host.CommandHandler<ChangeAdminPasswordCommand>()
            .HandleAsync(new ChangeAdminPasswordCommand("Secret123!", "weak", "weak"), default);

        await act.Should().ThrowAsync<ValidationException>();
    }

    // ---- CreateAdminUser ---------------------------------------------------

    [Fact]
    public async Task CreateAdminUser_Valid_ReturnsTempPassword_AndRequiresChange()
    {
        AdminUser? added = null;
        _host.AdminUsers.When(r => r.Add(Arg.Any<AdminUser>())).Do(ci => added = ci.Arg<AdminUser>());
        _host.AdminUsers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await _host.CommandHandler<CreateAdminUserCommand, AdminUserCreatedDto>()
            .HandleAsync(new CreateAdminUserCommand("Nova Pessoa", "nova@store.com", AdminRole.Support), default);

        result.TemporaryPassword.Should().NotBeNullOrWhiteSpace();
        result.User.Role.Should().Be(AdminRole.Support);
        result.User.MustChangePassword.Should().BeTrue();
        added.Should().NotBeNull();
        added!.MustChangePassword.Should().BeTrue();
        added.HasPassword.Should().BeTrue();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAdminUser_DuplicateEmail_ThrowsValidation()
    {
        _host.AdminUsers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        var act = () => _host.CommandHandler<CreateAdminUserCommand, AdminUserCreatedDto>()
            .HandleAsync(new CreateAdminUserCommand("Nova Pessoa", "dup@store.com", AdminRole.Finance), default);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task CreateAdminUser_InvalidRole_ThrowsValidation()
    {
        var act = () => _host.CommandHandler<CreateAdminUserCommand, AdminUserCreatedDto>()
            .HandleAsync(new CreateAdminUserCommand("Nova Pessoa", "nova@store.com", (AdminRole)99), default);

        await act.Should().ThrowAsync<ValidationException>();
    }

    // ---- UpdateAdminUser ---------------------------------------------------

    [Fact]
    public async Task UpdateAdminUser_ChangesRole_WhenNotLastAdmin()
    {
        var admin = Admin(role: AdminRole.Administrator);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.CountActiveAdministratorsAsync(Arg.Any<CancellationToken>()).Returns(2);

        await _host.CommandHandler<UpdateAdminUserCommand>()
            .HandleAsync(new UpdateAdminUserCommand(admin.Id, "Admin User", "admin@store.com", AdminRole.Support), default);

        admin.Role.Should().Be(AdminRole.Support);
    }

    [Fact]
    public async Task UpdateAdminUser_DemotingLastAdministrator_Throws()
    {
        var admin = Admin(role: AdminRole.Administrator);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.CountActiveAdministratorsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var act = () => _host.CommandHandler<UpdateAdminUserCommand>()
            .HandleAsync(new UpdateAdminUserCommand(admin.Id, "Admin User", "admin@store.com", AdminRole.Finance), default);

        await act.Should().ThrowAsync<BusinessRuleException>();
        admin.Role.Should().Be(AdminRole.Administrator);
    }

    [Fact]
    public async Task UpdateAdminUser_NotFound_Throws()
    {
        _host.AdminUsers.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((AdminUser?)null);

        var act = () => _host.CommandHandler<UpdateAdminUserCommand>()
            .HandleAsync(new UpdateAdminUserCommand(Guid.NewGuid(), "Nome", "x@store.com", AdminRole.Support), default);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---- SetAdminUserActive ------------------------------------------------

    [Fact]
    public async Task SetAdminUserActive_DeactivateLastAdministrator_Throws()
    {
        var admin = Admin(role: AdminRole.Administrator);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.CountActiveAdministratorsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var act = () => _host.CommandHandler<SetAdminUserActiveCommand>()
            .HandleAsync(new SetAdminUserActiveCommand(admin.Id, false), default);

        await act.Should().ThrowAsync<BusinessRuleException>();
        admin.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task SetAdminUserActive_Deactivate_WhenOtherAdminsExist_Succeeds()
    {
        var admin = Admin(role: AdminRole.Administrator);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _host.AdminUsers.CountActiveAdministratorsAsync(Arg.Any<CancellationToken>()).Returns(2);

        await _host.CommandHandler<SetAdminUserActiveCommand>()
            .HandleAsync(new SetAdminUserActiveCommand(admin.Id, false), default);

        admin.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task SetAdminUserActive_DeactivateNonAdministrator_Succeeds()
    {
        var admin = Admin(role: AdminRole.Support);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        await _host.CommandHandler<SetAdminUserActiveCommand>()
            .HandleAsync(new SetAdminUserActiveCommand(admin.Id, false), default);

        admin.IsActive.Should().BeFalse();
        await _host.AdminUsers.DidNotReceive().CountActiveAdministratorsAsync(Arg.Any<CancellationToken>());
    }

    // ---- ResetAdminPassword ------------------------------------------------

    [Fact]
    public async Task ResetAdminPassword_ReturnsTempPassword_AndRequiresChange()
    {
        var admin = Admin();
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _host.CommandHandler<ResetAdminPasswordCommand, AdminPasswordResetDto>()
            .HandleAsync(new ResetAdminPasswordCommand(admin.Id), default);

        result.TemporaryPassword.Should().NotBeNullOrWhiteSpace();
        admin.MustChangePassword.Should().BeTrue();
    }

    // ---- GetAdminMe --------------------------------------------------------

    [Fact]
    public async Task GetAdminMe_ActiveAdmin_ReturnsDto()
    {
        var admin = Admin(role: AdminRole.Finance);
        _host.CurrentUser.UserId.Returns(admin.Id);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _host.QueryHandler<GetAdminMeQuery, AuthenticatedAdminDto>()
            .HandleAsync(new GetAdminMeQuery(), default);

        result.Role.Should().Be(AdminRole.Finance);
        result.RoleLabel.Should().Be("Financeiro");
    }

    [Fact]
    public async Task GetAdminMe_InactiveAdmin_Throws()
    {
        var admin = Admin(active: false);
        _host.CurrentUser.UserId.Returns(admin.Id);
        _host.AdminUsers.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var act = () => _host.QueryHandler<GetAdminMeQuery, AuthenticatedAdminDto>()
            .HandleAsync(new GetAdminMeQuery(), default);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ---- ListRoles / ListAdminUsers ---------------------------------------

    [Fact]
    public async Task ListRoles_ReturnsAllRoles_IncludingAuditor()
    {
        var roles = await _host.QueryHandler<ListRolesQuery, IReadOnlyList<AdminRoleDto>>()
            .HandleAsync(new ListRolesQuery(), default);

        roles.Should().HaveCount(5);
        roles.Single(r => r.Value == AdminRole.Administrator).Label.Should().Be("Administrador");
        roles.Single(r => r.Value == AdminRole.Administrator).Permissions.Should().NotBeEmpty();
        // ADR-045 + rbac fix (db54384): Auditor vê auditoria e LGPD; "Controles
        // Operacionais" (Feature Flags) ficaram restritos ao Administrator.
        roles.Single(r => r.Value == AdminRole.Auditor).Permissions.Should()
            .BeEquivalentTo(new[] { "ViewAuditLog", "ViewDataPrivacy" });
    }

    [Fact]
    public async Task ListAdminUsers_MapsDtos()
    {
        var admins = new[] { Admin(email: "a@store.com"), Admin(role: AdminRole.Support, email: "b@store.com") };
        _host.AdminUsers.ListAsync(Arg.Any<CancellationToken>()).Returns(admins);

        var result = await _host.QueryHandler<ListAdminUsersQuery, IReadOnlyList<AdminUserDto>>()
            .HandleAsync(new ListAdminUsersQuery(), default);

        result.Should().HaveCount(2);
        result.Select(r => r.Email).Should().Contain(new[] { "a@store.com", "b@store.com" });
    }
}
