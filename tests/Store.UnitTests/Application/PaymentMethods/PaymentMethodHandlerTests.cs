using FluentValidation;
using NSubstitute;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.PaymentMethods.Commands;
using Store.Application.PaymentMethods.Queries;
using Store.Domain.Payments;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.PaymentMethods;

public sealed class PaymentMethodHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task SavePaymentMethod_PersistsAliasFromVault_NeverPan()
    {
        var customerId = Guid.NewGuid();
        var command = new SavePaymentMethodCommand(
            customerId, "Cliente Teste", "4111111111111111", 12, 2030, false);

        // host vault default returns a tok_fake_<guid>
        SavedPaymentMethod? captured = null;
        _host.SavedPaymentMethods
            .When(r => r.Add(Arg.Any<SavedPaymentMethod>()))
            .Do(ci => captured = ci.Arg<SavedPaymentMethod>());

        var handler = _host.CommandHandler<SavePaymentMethodCommand, Guid>();
        await handler.HandleAsync(command, default);

        captured.Should().NotBeNull();
        captured!.CustomerId.Should().Be(customerId);
        captured.Brand.Should().Be("Visa");
        captured.Last4Digits.Should().Be("1111");
        captured.AliasToken.Should().StartWith("tok_fake_");
        captured.AliasToken.Should().NotContain("4111111111111111");
    }

    [Fact]
    public async Task SavePaymentMethod_InvalidLuhn_FailsValidation()
    {
        var command = new SavePaymentMethodCommand(
            Guid.NewGuid(), "X", "4111111111111112", 12, 2030, false);

        var handler = _host.CommandHandler<SavePaymentMethodCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(command, default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task SavePaymentMethod_IsDefault_UnmarksOthers()
    {
        var customerId = Guid.NewGuid();
        var existing = new SavedPaymentMethod(
            customerId, "Visa", "X", "tok_fake_old", "0000", 12, 2030, isDefault: true);

        _host.SavedPaymentMethods
            .ListByCustomerAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(new[] { existing });

        var command = new SavePaymentMethodCommand(
            customerId, "Cliente", "4111111111111111", 1, 2031, IsDefault: true);

        var handler = _host.CommandHandler<SavePaymentMethodCommand, Guid>();
        await handler.HandleAsync(command, default);

        existing.IsDefault.Should().BeFalse();
    }

    [Fact]
    public async Task DeletePaymentMethod_OtherCustomer_ThrowsForbidden()
    {
        var ownerId = Guid.NewGuid();
        var stranger = Guid.NewGuid();
        var method = new SavedPaymentMethod(
            ownerId, "Visa", "X", "tok_fake_abc", "1234", 12, 2030, false);

        _host.SavedPaymentMethods
            .GetByIdAsync(method.Id, Arg.Any<CancellationToken>())
            .Returns(method);

        var handler = _host.CommandHandler<DeletePaymentMethodCommand>();
        var act = () => handler.HandleAsync(
            new DeletePaymentMethodCommand(method.Id, stranger, IsAdmin: false),
            default);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _host.SavedPaymentMethods.DidNotReceive().Remove(Arg.Any<SavedPaymentMethod>());
    }

    [Fact]
    public async Task DeletePaymentMethod_Admin_BypassesOwnership()
    {
        var ownerId = Guid.NewGuid();
        var method = new SavedPaymentMethod(
            ownerId, "Visa", "X", "tok_fake_abc", "1234", 12, 2030, false);

        _host.SavedPaymentMethods
            .GetByIdAsync(method.Id, Arg.Any<CancellationToken>())
            .Returns(method);

        var handler = _host.CommandHandler<DeletePaymentMethodCommand>();
        await handler.HandleAsync(
            new DeletePaymentMethodCommand(method.Id, Guid.NewGuid(), IsAdmin: true),
            default);

        _host.SavedPaymentMethods.Received(1).Remove(method);
    }

    [Fact]
    public async Task ListPaymentMethods_DtoHasNoAliasOrSensitiveFields()
    {
        var customerId = Guid.NewGuid();
        var method = new SavedPaymentMethod(
            customerId, "Visa", "Cliente", "tok_fake_xyz", "1234", 12, 2030, true);

        _host.SavedPaymentMethods
            .ListByCustomerAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(new[] { method });

        var handler = _host.QueryHandler<ListPaymentMethodsQuery, IReadOnlyList<Store.Application.PaymentMethods.Dtos.SavedPaymentMethodDto>>();
        var result = await handler.HandleAsync(new ListPaymentMethodsQuery(customerId), default);

        result.Should().HaveCount(1);
        var dto = result[0];
        dto.Brand.Should().Be("Visa");
        dto.Last4.Should().Be("1234");
        dto.IsDefault.Should().BeTrue();

        // Anti-regresso: o DTO não pode ter propriedade AliasToken / CardNumber / Cvv.
        var props = dto.GetType().GetProperties().Select(p => p.Name).ToArray();
        props.Should().NotContain("AliasToken");
        props.Should().NotContain("CardNumber");
        props.Should().NotContain("Cvv");
        props.Should().NotContain("Pan");
    }

    [Fact]
    public async Task SetDefaultPaymentMethod_FlipsTarget_UnmarksOthers()
    {
        var customerId = Guid.NewGuid();
        var target = new SavedPaymentMethod(
            customerId, "Visa", "X", "tok_fake_target", "1234", 12, 2030, false);
        var current = new SavedPaymentMethod(
            customerId, "Mastercard", "X", "tok_fake_other", "9999", 12, 2030, true);

        _host.SavedPaymentMethods
            .GetByIdAsync(target.Id, Arg.Any<CancellationToken>())
            .Returns(target);
        _host.SavedPaymentMethods
            .ListByCustomerAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(new[] { target, current });

        var handler = _host.CommandHandler<SetDefaultPaymentMethodCommand>();
        await handler.HandleAsync(
            new SetDefaultPaymentMethodCommand(target.Id, customerId, IsAdmin: false),
            default);

        target.IsDefault.Should().BeTrue();
        current.IsDefault.Should().BeFalse();
    }
}
