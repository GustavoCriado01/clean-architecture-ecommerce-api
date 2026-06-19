using NSubstitute;
using Store.Application.Carts.Recovery.Commands;
using Store.Application.Carts.Recovery.Dtos;
using Store.Domain.Carts;
using Store.UnitTests.Application._Infra;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Carts;

public sealed class RecoverCartCommandHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private static readonly DateTime Now = ApplicationTestHost.FixedUtcNow;

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankToken_ReturnsInvalid_WithoutLookup(string token)
    {
        var handler = _host.CommandHandler<RecoverCartCommand, RecoverCartResultDto>();

        var result = await handler.HandleAsync(new RecoverCartCommand(token), default);

        result.Outcome.Should().Be(RecoverCartOutcome.Invalid);
        await _host.AbandonedCartRecoveries.DidNotReceive()
            .GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnknownToken_ReturnsInvalid()
    {
        _host.AbandonedCartRecoveries.GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AbandonedCartRecovery?)null);

        var handler = _host.CommandHandler<RecoverCartCommand, RecoverCartResultDto>();
        var result = await handler.HandleAsync(new RecoverCartCommand("whatever"), default);

        result.Outcome.Should().Be(RecoverCartOutcome.Invalid);
        result.Cart.Should().BeNull();
    }

    [Fact]
    public async Task ExpiredToken_ReturnsExpired_AndMarksExpired()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(
            Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now.AddDays(-10), TimeSpan.FromDays(7));
        recovery.MarkSent(Now.AddDays(-10));
        _host.AbandonedCartRecoveries.GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(recovery);

        var handler = _host.CommandHandler<RecoverCartCommand, RecoverCartResultDto>();
        var result = await handler.HandleAsync(new RecoverCartCommand("expired"), default);

        result.Outcome.Should().Be(RecoverCartOutcome.Expired);
        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Expired);
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidToken_MarksClicked_AndReturnsCart()
    {
        var (recovery, _) = AbandonedCartRecovery.Create(
            Guid.NewGuid(), Guid.NewGuid(), "a@x.com", Now, TimeSpan.FromDays(7));
        recovery.MarkSent(Now);

        var cart = new Cart(recovery.CartId == Guid.Empty ? Guid.NewGuid() : Guid.NewGuid(), Now);
        cart.AddItem(TestFactories.SampleProduct(stock: 10), 2);

        _host.AbandonedCartRecoveries.GetByTokenHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(recovery);
        _host.Carts.GetByIdAsync(recovery.CartId, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<RecoverCartCommand, RecoverCartResultDto>();
        var result = await handler.HandleAsync(new RecoverCartCommand("good-token"), default);

        result.Outcome.Should().Be(RecoverCartOutcome.Valid);
        result.Cart.Should().NotBeNull();
        result.Cart!.Items.Should().ContainSingle();
        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Clicked);
        recovery.ClickedAt.Should().Be(Now);
    }
}
