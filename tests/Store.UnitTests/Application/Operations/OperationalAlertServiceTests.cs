using NSubstitute;
using Store.Application.Operations;
using Store.Domain.Operations;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Operations;

/// <summary>Dedup/reopen da Central de Alertas (ADR-041).</summary>
public sealed class OperationalAlertServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private IOperationalAlertService Sut => _host.Resolve<IOperationalAlertService>();

    private static OperationalAlertRequest Request(string dedup = "OrderStuck:abc") => new(
        OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, dedup,
        "title", "desc", "DetectionJob");

    [Fact]
    public async Task NewKey_CreatesAlert()
    {
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((OperationalAlert?)null);
        _host.OperationalAlerts.GetMostRecentByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((OperationalAlert?)null);

        var alert = await Sut.RaiseAsync(Request(), CancellationToken.None);

        alert.OccurrenceCount.Should().Be(1);
        alert.Status.Should().Be(OperationalAlertStatus.Open);
        _host.OperationalAlerts.Received(1).Add(Arg.Any<OperationalAlert>());
    }

    [Fact]
    public async Task ActiveKey_IncrementsOccurrence()
    {
        var existing = OperationalAlert.Raise(
            OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, "OrderStuck:abc",
            "t", "d", "DetectionJob", ApplicationTestHost.FixedUtcNow);
        _host.OperationalAlerts.GetActiveByDedupKeyAsync("OrderStuck:abc", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await Sut.RaiseAsync(Request(), CancellationToken.None);

        result.Should().BeSameAs(existing);
        result.OccurrenceCount.Should().Be(2);
        _host.OperationalAlerts.DidNotReceive().Add(Arg.Any<OperationalAlert>());
        _host.OperationalAlerts.Received(1).Update(existing);
    }

    [Fact]
    public async Task ResolvedRecently_Reopens()
    {
        var resolved = OperationalAlert.Raise(
            OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, "OrderStuck:abc",
            "t", "d", "DetectionJob", ApplicationTestHost.FixedUtcNow);
        // Resolvido há 30 min (< cooldown padrão 120).
        resolved.Resolve(Guid.NewGuid(), "fixed", ApplicationTestHost.FixedUtcNow.AddMinutes(-30));
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((OperationalAlert?)null);
        _host.OperationalAlerts.GetMostRecentByDedupKeyAsync("OrderStuck:abc", Arg.Any<CancellationToken>())
            .Returns(resolved);

        var result = await Sut.RaiseAsync(Request(), CancellationToken.None);

        result.Should().BeSameAs(resolved);
        result.Status.Should().Be(OperationalAlertStatus.Open);
        _host.OperationalAlerts.DidNotReceive().Add(Arg.Any<OperationalAlert>());
    }

    [Fact]
    public async Task ResolvedLongAgo_CreatesNewAlert()
    {
        var resolved = OperationalAlert.Raise(
            OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, "OrderStuck:abc",
            "t", "d", "DetectionJob", ApplicationTestHost.FixedUtcNow);
        // Resolvido há 5h (> cooldown) — UpdatedAt fica muito atrás de "agora" (FixedUtcNow).
        resolved.Resolve(Guid.NewGuid(), "fixed", ApplicationTestHost.FixedUtcNow.AddHours(-5));
        _host.OperationalAlerts.GetActiveByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((OperationalAlert?)null);
        _host.OperationalAlerts.GetMostRecentByDedupKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(resolved);

        await Sut.RaiseAsync(Request(), CancellationToken.None);

        _host.OperationalAlerts.Received(1).Add(Arg.Any<OperationalAlert>());
    }
}
