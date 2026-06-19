using NSubstitute;
using Store.Application.Operations;
using Store.Application.Operations.Commands;
using Store.Domain.Auditing;
using Store.Domain.Customers;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Operations;

public sealed class OperationalIssueCommandsTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    private readonly List<AdminAuditLog> _auditLogs = new();

    public OperationalIssueCommandsTests()
    {
        _host.AdminAuditLogs.When(r => r.Add(Arg.Any<AdminAuditLog>()))
            .Do(ci => _auditLogs.Add(ci.Arg<AdminAuditLog>()));
        _host.CurrentUser.UserId.Returns(Guid.NewGuid());
    }

    public void Dispose() => _host.Dispose();

    private OrderOperationalIssue OpenIssue(OperationalIssueType type = OperationalIssueType.RefundFailed)
    {
        var issue = OrderOperationalIssue.Open(
            Guid.NewGuid(), type, OperationalIssueSeverity.High, "falha", ApplicationTestHost.FixedUtcNow);
        _host.OperationalIssues.GetByIdAsync(issue.Id, Arg.Any<CancellationToken>()).Returns(issue);
        return issue;
    }

    [Fact]
    public async Task Resolve_SetsResolved_AndWritesAuditLog()
    {
        var issue = OpenIssue();

        await _host.CommandHandler<ResolveOperationalIssueCommand>()
            .HandleAsync(new ResolveOperationalIssueCommand(issue.Id, "estorno manual confirmado"), default);

        issue.Status.Should().Be(OperationalIssueStatus.Resolved);
        _auditLogs.Should().ContainSingle(l => l.Action == AdminAuditAction.OperationalIssueResolved);
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ignore_SetsIgnored_AndWritesAuditLog()
    {
        var issue = OpenIssue();

        await _host.CommandHandler<IgnoreOperationalIssueCommand>()
            .HandleAsync(new IgnoreOperationalIssueCommand(issue.Id, "não aplicável"), default);

        issue.Status.Should().Be(OperationalIssueStatus.Ignored);
        _auditLogs.Should().ContainSingle(l => l.Action == AdminAuditAction.OperationalIssueIgnored);
    }

    [Fact]
    public async Task Retry_NonRetryableType_Throws()
    {
        var issue = OpenIssue(OperationalIssueType.OrderStuck);

        var act = () => _host.CommandHandler<RetryOperationalIssueCommand>()
            .HandleAsync(new RetryOperationalIssueCommand(issue.Id), default);

        await act.Should().ThrowAsync<Store.Application.Common.BusinessRuleException>();
    }
}

public sealed class ResilienceMaintenanceServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task ExpireAwaitingPaymentOrders_ExpiresOrder_AndSaves()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 5);
        var order = Order.Create("ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();

        _host.Orders
            .GetExpirableAwaitingPaymentAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { order });

        var service = _host.Resolve<IResilienceMaintenanceService>();
        var count = await service.ExpireAwaitingPaymentOrdersAsync(100, default);

        count.Should().Be(1);
        order.Status.Should().Be(OrderStatus.Expired);
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
