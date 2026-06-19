using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging.Abstractions;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Emails;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class HangfireEmailDispatcherTests
{
    private static readonly DateTime Now = new(2026, 5, 29, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task EnqueueAsync_CreatesPendingLog_SavesAndEnqueues()
    {
        var logs = Substitute.For<IEmailLogRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);
        var jobs = Substitute.For<IBackgroundJobClient>();

        EmailLog? captured = null;
        logs.When(r => r.Add(Arg.Any<EmailLog>())).Do(ci => captured = ci.Arg<EmailLog>());

        var dispatcher = new HangfireEmailDispatcher(
            logs, uow, clock, jobs, NullLogger<HangfireEmailDispatcher>.Instance);

        var model = new Dictionary<string, string> { ["customerName"] = "Ana", ["code"] = "123456" };
        var id = await dispatcher.EnqueueAsync(
            "customer.account.email_confirmation", "ana@example.com", model, "corr-1", CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.Status.Should().Be(EmailStatus.Pending);
        captured.TemplateKey.Should().Be("customer.account.email_confirmation");
        captured.ToEmail.Should().Be("ana@example.com");
        captured.CorrelationId.Should().Be("corr-1");
        captured.PayloadJson.Should().Contain("Ana").And.Contain("123456");
        id.Should().Be(captured.Id);

        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        jobs.Received(1).Create(Arg.Any<Job>(), Arg.Any<IState>());
    }

    [Fact]
    public async Task EnqueueAsync_EnqueuesAfterSave()
    {
        var logs = Substitute.For<IEmailLogRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);
        var jobs = Substitute.For<IBackgroundJobClient>();

        var savedBeforeEnqueue = false;
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(1));
        jobs.Create(Arg.Any<Job>(), Arg.Any<IState>())
            .Returns(_ =>
            {
                savedBeforeEnqueue = uow.ReceivedCalls().Any();
                return "job-1";
            });

        var dispatcher = new HangfireEmailDispatcher(
            logs, uow, clock, jobs, NullLogger<HangfireEmailDispatcher>.Instance);

        await dispatcher.EnqueueAsync(
            "admin.sale.created", "admin@loja.com",
            new Dictionary<string, string>(), null, CancellationToken.None);

        savedBeforeEnqueue.Should().BeTrue("o EmailLog precisa estar commitado antes do worker pegar o job");
    }
}
