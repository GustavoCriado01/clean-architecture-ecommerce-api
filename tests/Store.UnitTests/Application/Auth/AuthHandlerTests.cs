using FluentValidation;
using Store.Application.Auth.Commands;
using Store.Application.Auth.Dtos;
using Store.Application.Auth.Queries;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Application.Auth;

public sealed class AuthHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    // ---- Register --------------------------------------------------------

    [Fact]
    public async Task Register_HappyPath_HashesPasswordGeneratesCodeAndSendsEmail()
    {
        _host.Customers.ExistsByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(false);

        var handler = _host.CommandHandler<RegisterCommand, RegisterResultDto>();
        var result = await handler.HandleAsync(
            new RegisterCommand("Ana Silva", "ana@example.com", "11999999999", "Senha123!", "Senha123!", AcceptedTerms: true),
            default);

        result.Email.Should().Be("ana@example.com");
        result.EmailConfirmationRequired.Should().BeTrue();
        _host.Customers.Received(1).Add(Arg.Is<Customer>(c =>
            c.HasPassword
            && c.PasswordHash == "hashed:Senha123!"
            && !c.IsEmailConfirmed
            && !string.IsNullOrEmpty(c.EmailConfirmationCode)));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _host.EmailDispatcher.Received(1).EnqueueAsync(
            "customer.account.email_confirmation",
            "ana@example.com",
            Arg.Any<IDictionary<string, string>>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_DuplicateEmail_Throws()
    {
        _host.Customers.ExistsByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<RegisterCommand, RegisterResultDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new RegisterCommand("Ana", "ana@example.com", "11999999999", "Senha123!", "Senha123!", AcceptedTerms: true), default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*ana@example.com*");

        _host.Customers.DidNotReceive().Add(Arg.Any<Customer>());
    }

    [Fact]
    public async Task Register_WeakPassword_ValidatorFails()
    {
        var handler = _host.CommandHandler<RegisterCommand, RegisterResultDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new RegisterCommand("Ana", "ana@example.com", "11999999999", "123", "123"), default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Register_ConfirmPasswordMismatch_ValidatorFails()
    {
        var handler = _host.CommandHandler<RegisterCommand, RegisterResultDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(
                    new RegisterCommand("Ana", "ana@example.com", "11999999999", "Senha123!", "Diferente9!"),
                    default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*conferem*");
    }

    // ---- Login -----------------------------------------------------------

    [Fact]
    public async Task Login_HappyPath_ReturnsUser()
    {
        var customer = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        customer.SetPasswordHash("hashed:secret123");
        customer.MarkEmailAsConfirmed();
        _host.Customers.GetByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        var result = await handler.HandleAsync(new LoginCommand("ana@example.com", "secret123"), default);

        result.UserId.Should().Be(customer.Id);
        result.Role.Should().Be("Customer");
    }

    [Fact]
    public async Task Login_EmailNotConfirmed_RecentAccount_Succeeds_NotBlocked()
    {
        // HOTFIX — confirmação não bloqueia mais o login. Conta recém-criada e
        // não confirmada entra normalmente e pode comprar (PurchaseBlocked=false).
        var customer = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        customer.SetPasswordHash("hashed:secret123");
        _host.Customers.GetByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        var result = await handler.HandleAsync(new LoginCommand("ana@example.com", "secret123"), default);

        result.EmailConfirmed.Should().BeFalse();
        result.PurchaseBlocked.Should().BeFalse();
    }

    [Fact]
    public async Task Login_Unconfirmed_Over30Days_Succeeds_ButPurchaseBlocked()
    {
        // Cadastro com mais de 30 dias e sem confirmação: login passa, mas o DTO
        // marca PurchaseBlocked=true (o checkout é que bloqueia).
        // CreatedAt bem no passado para ficar > 30 dias sob qualquer clock do host.
        var customer = new Customer("Bia", new Email("bia@example.com"), "11999999999",
            now: new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        customer.SetPasswordHash("hashed:secret123");
        _host.Customers.GetByEmailAsync("bia@example.com", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        var result = await handler.HandleAsync(new LoginCommand("bia@example.com", "secret123"), default);

        result.EmailConfirmed.Should().BeFalse();
        result.PurchaseBlocked.Should().BeTrue();
    }

    [Fact]
    public async Task Login_AdminWithoutConfirmedEmail_BypassesCheck()
    {
        // Mesmo sem MarkEmailAsConfirmed, Admin entra (segurança contra lockout
        // do admin caso o seed rode antes da migration de confirmação).
        var customer = new Customer("Admin", new Email("admin@store.local"), "11999999999");
        customer.PromoteToAdmin();
        customer.SetPasswordHash("hashed:adminpass");
        _host.Customers.GetByEmailAsync("admin@store.local", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        var result = await handler.HandleAsync(new LoginCommand("admin@store.local", "adminpass"), default);
        result.Role.Should().Be("Admin");
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsInvalidCredentials()
    {
        var customer = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        customer.SetPasswordHash("hashed:secret123");
        _host.Customers.GetByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new LoginCommand("ana@example.com", "wrong"), default))
            .Should().ThrowAsync<InvalidCredentialsException>();
    }

    [Fact]
    public async Task Login_UnknownEmail_ThrowsInvalidCredentials()
    {
        _host.Customers.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Customer?)null);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new LoginCommand("ghost@example.com", "secret123"), default))
            .Should().ThrowAsync<InvalidCredentialsException>();
    }

    [Fact]
    public async Task Login_CustomerWithoutPassword_ThrowsInvalidCredentials()
    {
        // Legacy customer (created before auth migration) — has no password hash.
        var customer = new Customer("Legacy", new Email("legacy@example.com"), "11999999999");
        _host.Customers.GetByEmailAsync("legacy@example.com", Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<LoginCommand, AuthenticatedUserDto>();
        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new LoginCommand("legacy@example.com", "anything"), default))
            .Should().ThrowAsync<InvalidCredentialsException>();
    }

    // ---- Me -----------------------------------------------------------

    [Fact]
    public async Task GetMe_HappyPath_ReturnsCurrentUser()
    {
        var customer = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        _host.CurrentUser.UserId.Returns(customer.Id);
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.QueryHandler<GetMeQuery, AuthenticatedUserDto>();
        var result = await handler.HandleAsync(new GetMeQuery(), default);

        result.UserId.Should().Be(customer.Id);
        result.Email.Should().Be("ana@example.com");
    }

    [Fact]
    public async Task GetMe_NoCurrentUser_ThrowsUnauthorized()
    {
        _host.CurrentUser.UserId.Returns((Guid?)null);

        var handler = _host.QueryHandler<GetMeQuery, AuthenticatedUserDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetMeQuery(), default))
            .Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task GetMe_UserGoneFromDb_ThrowsNotFound()
    {
        _host.CurrentUser.UserId.Returns(Guid.NewGuid());
        _host.Customers.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Customer?)null);

        var handler = _host.QueryHandler<GetMeQuery, AuthenticatedUserDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetMeQuery(), default))
            .Should().ThrowAsync<NotFoundException>();
    }
}
