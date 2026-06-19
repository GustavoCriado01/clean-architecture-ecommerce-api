using Store.Domain.Exceptions;
using Store.Domain.Operations;

namespace Store.UnitTests.Domain.Operations;

public class OrderOperationalIssueTests
{
    private static readonly DateTime Now = new(2026, 6, 9, 12, 0, 0, DateTimeKind.Utc);

    private static OrderOperationalIssue Open() => OrderOperationalIssue.Open(
        Guid.NewGuid(), OperationalIssueType.RefundFailed, OperationalIssueSeverity.High, "falha", Now);

    [Fact]
    public void Open_StartsOpen()
    {
        var i = Open();
        i.Status.Should().Be(OperationalIssueStatus.Open);
        i.RetryCount.Should().Be(0);
        i.IsTerminal().Should().BeFalse();
    }

    [Fact]
    public void Resolve_SetsResolvedAndAdmin()
    {
        var i = Open();
        var admin = Guid.NewGuid();
        i.Resolve("estornado", Now, admin);
        i.Status.Should().Be(OperationalIssueStatus.Resolved);
        i.Resolution.Should().Be("estornado");
        i.ResolvedByAdminUserId.Should().Be(admin);
        i.IsTerminal().Should().BeTrue();
    }

    [Fact]
    public void Resolve_WhenTerminal_Throws()
    {
        var i = Open();
        i.Resolve("ok", Now);
        var act = () => i.Resolve("again", Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void RegisterRetry_IncrementsAndSetsInProgress()
    {
        var i = Open();
        i.RegisterRetry(Now, "ainda falha");
        i.RetryCount.Should().Be(1);
        i.Status.Should().Be(OperationalIssueStatus.InProgress);
        i.LastError.Should().Be("ainda falha");
    }

    [Fact]
    public void Ignore_RequiresAdmin_SetsIgnored()
    {
        var i = Open();
        i.Ignore("não aplicável", Now, Guid.NewGuid());
        i.Status.Should().Be(OperationalIssueStatus.Ignored);
    }

    [Fact]
    public void Fail_SetsFailedTerminal()
    {
        var i = Open();
        i.Fail("esgotou", Now);
        i.Status.Should().Be(OperationalIssueStatus.Failed);
        i.IsTerminal().Should().BeTrue();
    }
}
