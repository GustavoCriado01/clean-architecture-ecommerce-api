using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Domain.Exceptions;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;
using Store.Infrastructure.Services.Vault;

namespace Store.UnitTests.Infrastructure.Vault;

public sealed class FakeAliasVaultTests
{
    private static FakeAliasVault Sut(
        FakePaymentMode mode = FakePaymentMode.AlwaysApprove,
        ILogger<FakeAliasVault>? logger = null)
    {
        var options = Substitute.For<IOptionsMonitor<PaymentGatewayOptions>>();
        options.CurrentValue.Returns(new PaymentGatewayOptions { Mode = mode });
        return new FakeAliasVault(options, logger ?? NullLogger<FakeAliasVault>.Instance);
    }

    [Fact]
    public async Task RegisterCard_ValidVisa_ReturnsAliasAndDetectsBrand()
    {
        var result = await Sut().RegisterCardAsync(
            new CardRegistration("4111111111111111", "Cliente", 12, 2030),
            default);

        result.AliasToken.Should().StartWith("tok_fake_");
        result.AliasToken.Length.Should().BeGreaterThan(20);
        result.Brand.Should().Be(CardBrand.Visa);
        result.Last4Digits.Should().Be("1111");
    }

    [Fact]
    public async Task RegisterCard_InvalidLuhn_Throws()
    {
        var act = () => Sut().RegisterCardAsync(
            new CardRegistration("4111111111111112", "X", 12, 2030),
            default);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*inválido*");
    }

    [Fact]
    public async Task RegisterCard_AliasIsUnique()
    {
        var sut = Sut();
        var a = await sut.RegisterCardAsync(new CardRegistration("4111111111111111", "X", 12, 2030), default);
        var b = await sut.RegisterCardAsync(new CardRegistration("4111111111111111", "X", 12, 2030), default);
        a.AliasToken.Should().NotBe(b.AliasToken);
    }

    [Fact]
    public async Task RegisterCard_DoesNotLogPan()
    {
        // Critical: PAN never appears in any log entry.
        var logger = new ListLogger<FakeAliasVault>();
        var sut = Sut(logger: logger);

        const string pan = "4111111111111111";
        await sut.RegisterCardAsync(new CardRegistration(pan, "Cliente", 12, 2030), default);

        logger.Entries.Should().NotBeEmpty();
        foreach (var entry in logger.Entries)
            entry.Should().NotContain(pan);
    }

    [Fact]
    public async Task ChargeAsync_ApproveMode_ReturnsApproved()
    {
        var result = await Sut(FakePaymentMode.AlwaysApprove)
            .ChargeAsync("tok_fake_abc", "123", new Money(100m), "idem-key", default);

        result.Approved.Should().BeTrue();
        result.RefusalReason.Should().BeNull();
    }

    [Fact]
    public async Task ChargeAsync_RefuseMode_ReturnsRefused()
    {
        var result = await Sut(FakePaymentMode.AlwaysRefuse)
            .ChargeAsync("tok_fake_abc", "123", new Money(100m), "idem-key", default);

        result.Approved.Should().BeFalse();
        result.RefusalReason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ChargeAsync_EmptyAlias_Throws()
    {
        var act = () => Sut().ChargeAsync("", "123", new Money(100m), "idem-key", default);
        await act.Should().ThrowAsync<DomainException>().WithMessage("*Alias*");
    }

    [Fact]
    public async Task ChargeAsync_EmptyCvv_Throws()
    {
        var act = () => Sut().ChargeAsync("tok_fake_abc", "", new Money(100m), "idem-key", default);
        await act.Should().ThrowAsync<DomainException>().WithMessage("*CVV*");
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Entries { get; } = new();

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add(formatter(state, exception));

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }
}
