using Store.Domain.Configuration;
using Store.Domain.Exceptions;

namespace Store.UnitTests.Domain.Configuration;

public class FeatureFlagTests
{
    private static readonly DateTime Now = new(2026, 6, 18, 12, 0, 0, DateTimeKind.Utc);

    private static FeatureFlag Critical() => new(
        "Payments.FastCheckoutEnabled", "Pagamento rápido", "desc",
        FeatureFlagCategory.Payments, defaultValue: true, isCritical: true, requiresReasonToChange: true, Now);

    [Fact]
    public void Change_ToDifferentValue_WithReason_UpdatesAndReturnsTrue()
    {
        var flag = Critical();
        var admin = Guid.NewGuid();

        var changed = flag.Change(false, "Mercado Pago instável", admin, Now);

        changed.Should().BeTrue();
        flag.IsEnabled.Should().BeFalse();
        flag.LastChangedByAdminUserId.Should().Be(admin);
        flag.LastChangeReason.Should().Be("Mercado Pago instável");
    }

    [Fact]
    public void Change_SameValue_IsNoOp_ReturnsFalse()
    {
        var flag = Critical(); // default enabled=true
        var changed = flag.Change(true, null, Guid.NewGuid(), Now);
        changed.Should().BeFalse();
    }

    [Fact]
    public void Change_Critical_WithoutReason_Throws()
    {
        var flag = Critical();
        var act = () => flag.Change(false, "  ", Guid.NewGuid(), Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SyncCatalog_DoesNotChangeOperationalValue()
    {
        var flag = Critical();
        flag.Change(false, "motivo", Guid.NewGuid(), Now);

        flag.SyncCatalog("Novo nome", "nova desc", FeatureFlagCategory.Payments,
            defaultValue: true, isCritical: true, requiresReasonToChange: true, Now);

        flag.IsEnabled.Should().BeFalse(); // valor operacional preservado
        flag.Name.Should().Be("Novo nome");
    }
}
