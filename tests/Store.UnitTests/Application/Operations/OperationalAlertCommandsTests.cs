using NSubstitute;
using Store.Application.Abstractions.Messaging;
using Store.Application.Common;
using Store.Application.Operations.Commands;
using Store.Domain.Operations;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Operations;

// ADR-044 — resolver/ignorar um alerta CRÍTICO exige nota. Alertas não-críticos
// continuam dispensando nota.
public sealed class OperationalAlertCommandsTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public OperationalAlertCommandsTests()
    {
        _host.CurrentUser.UserId.Returns(Guid.NewGuid());
    }

    public void Dispose() => _host.Dispose();

    private OperationalAlert CriticalAlert() => OperationalAlert.Raise(
        OperationalAlertType.OrderStuck, OperationalAlertSeverity.Critical, $"OrderStuck:{Guid.NewGuid():N}",
        "Pedido travado", "descrição", "DetectionJob", ApplicationTestHost.FixedUtcNow);

    private OperationalAlert WarningAlert() => OperationalAlert.Raise(
        OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, $"OrderStuck:{Guid.NewGuid():N}",
        "Pedido travado", "descrição", "DetectionJob", ApplicationTestHost.FixedUtcNow);

    [Fact]
    public async Task ResolveCriticalAlert_WithoutNote_Throws()
    {
        var alert = CriticalAlert();
        _host.OperationalAlerts.GetByIdAsync(alert.Id, Arg.Any<CancellationToken>()).Returns(alert);

        var handler = _host.CommandHandler<ResolveOperationalAlertCommand>();
        var act = () => handler.HandleAsync(new ResolveOperationalAlertCommand(alert.Id, Note: null), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.NoteRequired);
        alert.Status.Should().Be(OperationalAlertStatus.Open);
    }

    [Fact]
    public async Task ResolveCriticalAlert_WithNote_Succeeds()
    {
        var alert = CriticalAlert();
        _host.OperationalAlerts.GetByIdAsync(alert.Id, Arg.Any<CancellationToken>()).Returns(alert);

        var handler = _host.CommandHandler<ResolveOperationalAlertCommand>();
        await handler.HandleAsync(new ResolveOperationalAlertCommand(alert.Id, "verifiquei e o pedido foi tratado"), default);

        alert.Status.Should().Be(OperationalAlertStatus.Resolved);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IgnoreCriticalAlert_WithoutNote_Throws()
    {
        var alert = CriticalAlert();
        _host.OperationalAlerts.GetByIdAsync(alert.Id, Arg.Any<CancellationToken>()).Returns(alert);

        var handler = _host.CommandHandler<IgnoreOperationalAlertCommand>();
        var act = () => handler.HandleAsync(new IgnoreOperationalAlertCommand(alert.Id, Note: null), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.NoteRequired);
        alert.Status.Should().Be(OperationalAlertStatus.Open);
    }

    [Fact]
    public async Task ResolveWarningAlert_WithoutNote_Succeeds()
    {
        var alert = WarningAlert();
        _host.OperationalAlerts.GetByIdAsync(alert.Id, Arg.Any<CancellationToken>()).Returns(alert);

        var handler = _host.CommandHandler<ResolveOperationalAlertCommand>();
        await handler.HandleAsync(new ResolveOperationalAlertCommand(alert.Id, Note: null), default);

        alert.Status.Should().Be(OperationalAlertStatus.Resolved);
    }
}
