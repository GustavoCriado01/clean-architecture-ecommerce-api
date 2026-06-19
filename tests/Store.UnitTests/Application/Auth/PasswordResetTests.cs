using FluentValidation;
using Store.Application.Auth.Commands;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Application.Auth;

public sealed class PasswordResetTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    public void Dispose() => _host.Dispose();

    private Customer BuildCustomerWithPassword(string passwordHash = "hashed:OldStrongPass1!")
    {
        var customer = new Customer("Ana Silva", new Email("ana@example.com"), "11999999999");
        customer.SetPasswordHash(passwordHash);
        customer.MarkEmailAsConfirmed();
        return customer;
    }

    // BUGFIX SPRINT — forgot-password gera token e envia e-mail quando o customer existe.
    [Fact]
    public async Task ForgotPassword_ExistingEmail_GeneratesCodeAndSendsEmail()
    {
        var customer = BuildCustomerWithPassword();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ForgotPasswordCommand>();
        await handler.HandleAsync(new ForgotPasswordCommand(customer.Email.Value), default);

        customer.PasswordResetCode.Should().NotBeNullOrEmpty();
        customer.PasswordResetCodeExpiresAt.Should().NotBeNull();
        await _host.EmailDispatcher.Received(1).EnqueueAsync(
            "customer.account.password_reset",
            customer.Email.Value,
            Arg.Is<IDictionary<string, string>>(d => d.ContainsKey("code")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // BUGFIX SPRINT — forgot-password com e-mail desconhecido é silencioso (não vaza).
    [Fact]
    public async Task ForgotPassword_UnknownEmail_StaysSilentAndDoesNotSendEmail()
    {
        _host.Customers
            .GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Customer?)null);

        var handler = _host.CommandHandler<ForgotPasswordCommand>();
        await handler.HandleAsync(new ForgotPasswordCommand("ghost@example.com"), default);

        await _host.EmailDispatcher.DidNotReceive().EnqueueAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<IDictionary<string, string>>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // BUGFIX SPRINT — reset-password com token válido troca a senha e invalida o token.
    [Fact]
    public async Task ResetPassword_ValidToken_ChangesHashAndConsumesToken()
    {
        var customer = BuildCustomerWithPassword();
        var code = customer.RequestPasswordReset();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ResetPasswordCommand>();
        await handler.HandleAsync(
            new ResetPasswordCommand(customer.Email.Value, code, "NewStrong1!", "NewStrong1!"),
            default);

        customer.PasswordHash.Should().Be("hashed:NewStrong1!");
        customer.PasswordResetCode.Should().BeNull();
        customer.PasswordResetCodeExpiresAt.Should().BeNull();
    }

    // BUGFIX SPRINT — reset-password com token errado falha.
    [Fact]
    public async Task ResetPassword_WrongCode_ThrowsValidation()
    {
        var customer = BuildCustomerWithPassword();
        customer.RequestPasswordReset();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ResetPasswordCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ResetPasswordCommand(customer.Email.Value, "000000", "NewStrong1!", "NewStrong1!"),
                default))
            .Should().ThrowAsync<ValidationException>();
        customer.PasswordHash.Should().Be("hashed:OldStrongPass1!");
    }

    // BUGFIX SPRINT — reset-password sem token ativo falha.
    [Fact]
    public async Task ResetPassword_NoActiveToken_ThrowsValidation()
    {
        var customer = BuildCustomerWithPassword();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ResetPasswordCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ResetPasswordCommand(customer.Email.Value, "123456", "NewStrong1!", "NewStrong1!"),
                default))
            .Should().ThrowAsync<ValidationException>();
    }

    // BUGFIX SPRINT — reset-password com senha fraca falha na validação.
    [Fact]
    public async Task ResetPassword_WeakPassword_ThrowsValidation()
    {
        var customer = BuildCustomerWithPassword();
        var code = customer.RequestPasswordReset();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ResetPasswordCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ResetPasswordCommand(customer.Email.Value, code, "weak", "weak"),
                default))
            .Should().ThrowAsync<ValidationException>();
    }

    // BUGFIX SPRINT — reutilização: após sucesso o token vira null, segunda chamada falha.
    [Fact]
    public async Task ResetPassword_TokenCannotBeReused()
    {
        var customer = BuildCustomerWithPassword();
        var code = customer.RequestPasswordReset();
        _host.Customers
            .GetByEmailAsync(customer.Email.Value, Arg.Any<CancellationToken>())
            .Returns(customer);

        var handler = _host.CommandHandler<ResetPasswordCommand>();
        await handler.HandleAsync(
            new ResetPasswordCommand(customer.Email.Value, code, "FirstStrong1!", "FirstStrong1!"),
            default);

        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ResetPasswordCommand(customer.Email.Value, code, "OtherStrong1!", "OtherStrong1!"),
                default))
            .Should().ThrowAsync<ValidationException>();
    }
}

// BUGFIX SPRINT — testes de domínio para o token de reset (TTL).
public sealed class CustomerPasswordResetDomainTests
{
    private static Customer BuildCustomer()
    {
        var c = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        c.SetPasswordHash("hashed:OldStrong1!");
        return c;
    }

    [Fact]
    public void RequestPasswordReset_WithoutPassword_Throws()
    {
        var c = new Customer("Ana", new Email("ana@example.com"), "11999999999");
        var act = () => c.RequestPasswordReset();
        act.Should().Throw<Store.Domain.Exceptions.DomainException>();
    }

    [Fact]
    public void ResetPassword_Expired_Throws()
    {
        var c = BuildCustomer();
        var now = DateTime.UtcNow;
        var code = c.RequestPasswordReset(now, TimeSpan.FromMinutes(5));
        var future = now.AddMinutes(10);

        var act = () => c.ResetPassword(code, "hashed:New", future);
        act.Should().Throw<Store.Domain.Exceptions.DomainException>();
    }
}
