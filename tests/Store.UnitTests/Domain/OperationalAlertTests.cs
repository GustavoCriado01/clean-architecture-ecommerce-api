using Store.Domain.Exceptions;
using Store.Domain.Operations;

namespace Store.UnitTests.Domain;

public class OperationalAlertTests
{
    private static readonly DateTime Now = new(2026, 6, 16, 12, 0, 0, DateTimeKind.Utc);

    private static OperationalAlert New() => OperationalAlert.Raise(
        OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning, "k", "t", "d", "Job", Now);

    [Fact]
    public void Raise_StartsOpenWithOneOccurrence()
    {
        var a = New();
        a.Status.Should().Be(OperationalAlertStatus.Open);
        a.OccurrenceCount.Should().Be(1);
        a.IsActive().Should().BeTrue();
    }

    [Fact]
    public void RegisterOccurrence_Increments_AndEscalates()
    {
        var a = New();
        a.RegisterOccurrence(Now.AddMinutes(1), "boom", OperationalAlertSeverity.Critical);
        a.OccurrenceCount.Should().Be(2);
        a.Severity.Should().Be(OperationalAlertSeverity.Critical);
        a.LastError.Should().Be("boom");
    }

    [Fact]
    public void AcknowledgeThenResolve_TracksAdminAndNote()
    {
        var a = New();
        var admin = Guid.NewGuid();
        a.Acknowledge(admin, Now);
        a.Status.Should().Be(OperationalAlertStatus.Acknowledged);
        a.Resolve(admin, "ok", Now.AddMinutes(5));
        a.Status.Should().Be(OperationalAlertStatus.Resolved);
        a.ResolvedByAdminUserId.Should().Be(admin);
        a.ResolutionNote.Should().Be("ok");
        a.IsTerminal().Should().BeTrue();
    }

    [Fact]
    public void Reopen_ClearsTerminalState()
    {
        var a = New();
        a.Resolve(Guid.NewGuid(), "x", Now);
        a.Reopen(Now.AddMinutes(10), "again");
        a.Status.Should().Be(OperationalAlertStatus.Open);
        a.ResolvedAt.Should().BeNull();
        a.OccurrenceCount.Should().Be(2);
    }

    [Fact]
    public void Acknowledge_OnTerminal_Throws()
    {
        var a = New();
        a.Ignore(Guid.NewGuid(), null, Now);
        var act = () => a.Acknowledge(Guid.NewGuid(), Now);
        act.Should().Throw<DomainException>();
    }
}
