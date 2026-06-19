using NSubstitute;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Application.FeatureFlags.Commands;
using Store.Application.Operations;
using Store.Domain.Configuration;
using Store.Domain.Exceptions;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.FeatureFlags;

public sealed class FeatureFlagHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public FeatureFlagHandlerTests()
    {
        _host.CurrentUser.UserId.Returns(Guid.NewGuid());
    }

    public void Dispose() => _host.Dispose();

    private FeatureFlag SeedFlag(string key, bool critical, bool enabled = true)
    {
        var flag = new FeatureFlag(key, key, "desc", FeatureFlagCategory.Payments,
            defaultValue: true, isCritical: critical, requiresReasonToChange: critical, ApplicationTestHost.FixedUtcNow);
        if (!enabled) flag.Change(false, "seed", Guid.NewGuid(), ApplicationTestHost.FixedUtcNow);
        _host.FeatureFlags.GetByKeyAsync(key, Arg.Any<CancellationToken>()).Returns(flag);
        return flag;
    }

    [Fact]
    public async Task Set_UnknownKey_ThrowsNotFound()
    {
        _host.FeatureFlags.GetByKeyAsync("Nope", Arg.Any<CancellationToken>()).Returns((FeatureFlag?)null);
        var handler = _host.CommandHandler<SetFeatureFlagCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new SetFeatureFlagCommand("Nope", false, "x"), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Set_CriticalWithoutReason_Throws()
    {
        SeedFlag(FeatureFlagKeys.Payments.FastCheckoutEnabled, critical: true);
        var handler = _host.CommandHandler<SetFeatureFlagCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new SetFeatureFlagCommand(FeatureFlagKeys.Payments.FastCheckoutEnabled, false, null), default))
            .Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task Set_DisableCritical_AuditsAndRaisesAlert()
    {
        SeedFlag(FeatureFlagKeys.Payments.FastCheckoutEnabled, critical: true, enabled: true);
        var handler = _host.CommandHandler<SetFeatureFlagCommand>();

        await handler.HandleAsync(
            new SetFeatureFlagCommand(FeatureFlagKeys.Payments.FastCheckoutEnabled, false, "Gateway instável"), default);

        // O serviço real cria um novo alerta (sem alerta ativo prévio) → repo.Add.
        _host.OperationalAlerts.Received(1).Add(Arg.Any<Store.Domain.Operations.OperationalAlert>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Set_ReEnableCritical_ResolvesActiveAlert()
    {
        var key = FeatureFlagKeys.Payments.FastCheckoutEnabled;
        SeedFlag(key, critical: true, enabled: false);

        // Há um alerta ativo da chave → religar deve resolvê-lo (repo.Update).
        var active = Store.Domain.Operations.OperationalAlert.Raise(
            Store.Domain.Operations.OperationalAlertType.FeatureFlagDisabled,
            Store.Domain.Operations.OperationalAlertSeverity.Warning,
            $"FeatureFlagDisabled:{key}", "t", "d", "FeatureFlag", ApplicationTestHost.FixedUtcNow);
        _host.OperationalAlerts.GetActiveByDedupKeyAsync($"FeatureFlagDisabled:{key}", Arg.Any<CancellationToken>())
            .Returns(active);

        var handler = _host.CommandHandler<SetFeatureFlagCommand>();
        await handler.HandleAsync(new SetFeatureFlagCommand(key, true, "Normalizado"), default);

        _host.OperationalAlerts.Received(1).Update(active);
    }

    [Fact]
    public async Task Set_SameValue_IsNoOp()
    {
        SeedFlag(FeatureFlagKeys.Store.CartEnabled, critical: false, enabled: true);
        var handler = _host.CommandHandler<SetFeatureFlagCommand>();

        await handler.HandleAsync(new SetFeatureFlagCommand(FeatureFlagKeys.Store.CartEnabled, true, null), default);

        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
