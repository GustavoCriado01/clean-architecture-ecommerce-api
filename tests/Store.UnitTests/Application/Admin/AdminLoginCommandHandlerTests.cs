using NSubstitute;
using Store.Application.Admin.Commands;
using Store.Application.Admin.Dtos;
using Store.Application.Auth.Commands;
using Store.Domain.Admin;
using Store.Domain.ValueObjects;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Admin;

public sealed class AdminLoginCommandHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private const string Password = "Secret123!";

    private AdminUser ActiveAdmin()
    {
        var admin = new AdminUser("Admin Teste", new Email("admin@example.com"),
            AdminRole.Administrator, ApplicationTestHost.FixedUtcNow);
        // host.PasswordHasher.Hash(x) => "hashed:x"; Verify casa quando bate.
        admin.ChangePassword(_host.PasswordHasher.Hash(Password));
        return admin;
    }

    private Store.Application.Abstractions.Messaging.ICommandHandler<AdminLoginCommand, AuthenticatedAdminDto> Handler()
        => _host.CommandHandler<AdminLoginCommand, AuthenticatedAdminDto>();

    [Fact]
    public async Task UnknownEmail_Throws_AndLogsLoginFailed()
    {
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AdminUser?)null);

        await FluentActions
            .Awaiting(() => Handler().HandleAsync(new AdminLoginCommand("ghost@example.com", Password), default))
            .Should().ThrowAsync<InvalidCredentialsException>();

        _host.AdminAccessLogs.Received().Add(Arg.Is<AdminAccessLog>(l => l.Event == AdminAccessEvent.LoginFailed));
    }

    [Fact]
    public async Task InactiveAccount_WithCorrectPassword_ThrowsInactive_AndLogsBlockedInactive()
    {
        // Senha CORRETA + conta inativa => mensagem específica (403 na API), para
        // o admin conseguir diagnosticar que basta reativar a conta.
        var admin = ActiveAdmin();
        admin.Deactivate();
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(admin);

        await FluentActions
            .Awaiting(() => Handler().HandleAsync(new AdminLoginCommand("admin@example.com", Password), default))
            .Should().ThrowAsync<InactiveAdminAccountException>();

        _host.AdminAccessLogs.Received().Add(Arg.Is<AdminAccessLog>(l => l.Event == AdminAccessEvent.LoginBlockedInactive));
    }

    [Fact]
    public async Task InactiveAccount_WithWrongPassword_ThrowsGeneric_NoEnumeration()
    {
        // Senha ERRADA + conta inativa => 401 genérico, indistinguível de senha
        // errada numa conta ativa (preserva proteção contra enumeração).
        var admin = ActiveAdmin();
        admin.Deactivate();
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(admin);

        await FluentActions
            .Awaiting(() => Handler().HandleAsync(new AdminLoginCommand("admin@example.com", "wrong"), default))
            .Should().ThrowAsync<InvalidCredentialsException>();
    }

    [Fact]
    public async Task WrongPassword_IncrementsCounter_AndLogsLoginFailed()
    {
        var admin = ActiveAdmin();
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(admin);

        await FluentActions
            .Awaiting(() => Handler().HandleAsync(new AdminLoginCommand("admin@example.com", "wrong"), default))
            .Should().ThrowAsync<InvalidCredentialsException>();

        admin.FailedLoginAttempts.Should().Be(1);
        _host.AdminAccessLogs.Received().Add(Arg.Is<AdminAccessLog>(l => l.Event == AdminAccessEvent.LoginFailed));
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LockedOutAccount_Throws_AndLogsLockedOut()
    {
        var admin = ActiveAdmin();
        admin.RegisterFailedLogin(ApplicationTestHost.FixedUtcNow, maxAttempts: 1,
            TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)); // bloqueia já
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(admin);

        await FluentActions
            .Awaiting(() => Handler().HandleAsync(new AdminLoginCommand("admin@example.com", Password), default))
            .Should().ThrowAsync<InvalidCredentialsException>();

        _host.AdminAccessLogs.Received().Add(Arg.Is<AdminAccessLog>(l => l.Event == AdminAccessEvent.LoginLockedOut));
    }

    [Fact]
    public async Task ValidCredentials_Succeeds_AndLogsLoginSucceeded()
    {
        var admin = ActiveAdmin();
        _host.AdminUsers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(admin);

        var result = await Handler().HandleAsync(new AdminLoginCommand("admin@example.com", Password), default);

        result.Email.Should().Be("admin@example.com");
        admin.LastLoginAt.Should().Be(ApplicationTestHost.FixedUtcNow);
        _host.AdminAccessLogs.Received().Add(Arg.Is<AdminAccessLog>(l => l.Event == AdminAccessEvent.LoginSucceeded));
    }
}
