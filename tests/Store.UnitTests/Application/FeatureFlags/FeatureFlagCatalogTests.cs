using Store.Application.FeatureFlags;

namespace Store.UnitTests.Application.FeatureFlags;

/// <summary>ADR-048: distinção entre flags efetivas e "planejadas" (sem efeito ainda).</summary>
public class FeatureFlagCatalogTests
{
    [Theory]
    [InlineData(FeatureFlagKeys.Store.CheckoutEnabled)]
    [InlineData(FeatureFlagKeys.Store.CartEnabled)]
    [InlineData(FeatureFlagKeys.Store.MaintenanceModeEnabled)]
    [InlineData(FeatureFlagKeys.Payments.Enabled)]
    [InlineData(FeatureFlagKeys.Payments.FastCheckoutEnabled)]
    [InlineData(FeatureFlagKeys.Shipping.QuoteProviderEnabled)]
    [InlineData(FeatureFlagKeys.Shipping.AutomaticShipmentCreationEnabled)]
    [InlineData(FeatureFlagKeys.Jobs.ConsistencyCheckEnabled)]
    [InlineData(FeatureFlagKeys.Jobs.AbandonedCartRecoveryEnabled)]
    public void EffectiveFlags_AreImplemented(string key)
    {
        FeatureFlagCatalog.IsImplemented(key).Should().BeTrue();
    }

    [Theory]
    [InlineData(FeatureFlagKeys.Payments.RefundsEnabled)]
    [InlineData(FeatureFlagKeys.Shipping.ShipmentCreationEnabled)]
    [InlineData(FeatureFlagKeys.Emails.Enabled)]
    [InlineData(FeatureFlagKeys.Emails.TransactionalEnabled)]
    [InlineData(FeatureFlagKeys.Emails.AbandonedCartEnabled)]
    [InlineData(FeatureFlagKeys.Emails.AutomaticSendingEnabled)]
    public void PlannedFlags_AreNotImplemented(string key)
    {
        FeatureFlagCatalog.IsImplemented(key).Should().BeFalse();
    }
}
