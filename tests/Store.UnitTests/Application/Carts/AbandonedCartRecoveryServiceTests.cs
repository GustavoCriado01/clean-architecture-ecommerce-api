using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Store.Application;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Carts;

public sealed class AbandonedCartRecoveryServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private static EligibleAbandonedCart SampleEligible() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Ana", "ana@example.com",
            new[] { new EligibleAbandonedCartItem(Guid.NewGuid(), "Mouse", 2, 50m, "BRL", null) });

    [Fact]
    public async Task Process_Disabled_DoesNothing()
    {
        // Caso "desligado" precisa sobrescrever as opções → provider dedicado.
        var query = Substitute.For<IAbandonedCartQueryService>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(query);
        services.AddSingleton(Substitute.For<IAbandonedCartRecoveryRepository>());
        services.AddSingleton(Substitute.For<IEmailDispatcher>());
        services.AddSingleton(Substitute.For<IUnitOfWork>());
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(ApplicationTestHost.FixedUtcNow);
        services.AddSingleton(clock);
        services.AddApplication();
        services.PostConfigure<AbandonedCartOptions>(o => o.Enabled = false);
        using var provider = services.BuildServiceProvider();

        var service = provider.GetRequiredService<IAbandonedCartRecoveryService>();
        var summary = await service.ProcessAbandonedCartsAsync(default);

        summary.Should().Be(AbandonedCartRunSummary.Empty);
        await query.DidNotReceive().GetEligibleAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Process_EligibleCart_CreatesRecovery_AndEnqueuesEmail()
    {
        var eligible = SampleEligible();
        _host.AbandonedCartQuery.GetEligibleAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { eligible });

        AbandonedCartRecovery? added = null;
        _host.AbandonedCartRecoveries.When(r => r.Add(Arg.Any<AbandonedCartRecovery>()))
            .Do(ci => added = ci.Arg<AbandonedCartRecovery>());

        var service = _host.Resolve<IAbandonedCartRecoveryService>();
        var summary = await service.ProcessAbandonedCartsAsync(default);

        summary.Sent.Should().Be(1);
        summary.Failed.Should().Be(0);
        added.Should().NotBeNull();
        added!.CartId.Should().Be(eligible.CartId);
        added.Status.Should().Be(AbandonedCartRecoveryStatus.Sent);

        await _host.EmailDispatcher.Received(1).EnqueueAsync(
            "customer.cart.abandoned",
            "ana@example.com",
            Arg.Is<IDictionary<string, string>>(m => m.ContainsKey("recoveryToken") && m.ContainsKey("itemsHtml")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Process_EnqueueFails_MarksRecoveryFailed()
    {
        _host.AbandonedCartQuery.GetEligibleAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { SampleEligible() });

        AbandonedCartRecovery? added = null;
        _host.AbandonedCartRecoveries.When(r => r.Add(Arg.Any<AbandonedCartRecovery>()))
            .Do(ci => added = ci.Arg<AbandonedCartRecovery>());

        _host.EmailDispatcher.EnqueueAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IDictionary<string, string>>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns<Task<Guid>>(_ => throw new InvalidOperationException("hangfire down"));

        var service = _host.Resolve<IAbandonedCartRecoveryService>();
        var summary = await service.ProcessAbandonedCartsAsync(default);

        summary.Failed.Should().Be(1);
        summary.Sent.Should().Be(0);
        added!.Status.Should().Be(AbandonedCartRecoveryStatus.Failed);
    }

    [Fact]
    public async Task MarkRecoveredForCart_NoActiveRecovery_IsNoOp()
    {
        _host.AbandonedCartRecoveries.GetActiveByCartIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((AbandonedCartRecovery?)null);

        var service = _host.Resolve<IAbandonedCartRecoveryService>();
        await service.MarkRecoveredForCartAsync(Guid.NewGuid(), Guid.NewGuid(), default);

        _host.AbandonedCartRecoveries.DidNotReceive().Update(Arg.Any<AbandonedCartRecovery>());
    }

    [Fact]
    public async Task MarkRecoveredForCart_ActiveRecovery_MarksRecovered()
    {
        var now = ApplicationTestHost.FixedUtcNow;
        var (recovery, _) = AbandonedCartRecovery.Create(Guid.NewGuid(), Guid.NewGuid(), "a@x.com", now, TimeSpan.FromDays(7));
        recovery.MarkSent(now);
        _host.AbandonedCartRecoveries.GetActiveByCartIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(recovery);

        var orderId = Guid.NewGuid();
        var service = _host.Resolve<IAbandonedCartRecoveryService>();
        await service.MarkRecoveredForCartAsync(recovery.CartId, orderId, default);

        recovery.Status.Should().Be(AbandonedCartRecoveryStatus.Recovered);
        recovery.RecoveredOrderId.Should().Be(orderId);
        _host.AbandonedCartRecoveries.Received(1).Update(recovery);
    }
}
