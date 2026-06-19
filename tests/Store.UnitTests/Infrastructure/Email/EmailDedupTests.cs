using Hangfire;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Emails;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

/// <summary>
/// Deduplicação de e-mail (ADR-039): com chave de dedup já ativa, o envio é
/// ignorado; sem chave/sem duplicata, segue normalmente.
/// </summary>
public class EmailDedupTests
{
    private static (HangfireEmailDispatcher Sut, IEmailLogRepository Logs) Build(bool alreadyExists)
    {
        var logs = Substitute.For<IEmailLogRepository>();
        logs.ExistsActiveByDedupeKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(alreadyExists);
        var uow = Substitute.For<IUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 6, 16, 12, 0, 0, DateTimeKind.Utc));
        var jobs = Substitute.For<IBackgroundJobClient>();
        var sut = new HangfireEmailDispatcher(logs, uow, clock, jobs, NullLogger<HangfireEmailDispatcher>.Instance);
        return (sut, logs);
    }

    [Fact]
    public async Task DuplicateDedupeKey_SkipsSend()
    {
        var (sut, logs) = Build(alreadyExists: true);

        var id = await sut.EnqueueAsync(
            "order.paid", "a@b.com", new Dictionary<string, string>(), correlationId: "o1",
            CancellationToken.None, dedupeKey: "order.paid:o1");

        id.Should().Be(Guid.Empty);
        logs.DidNotReceive().Add(Arg.Any<EmailLog>());
    }

    [Fact]
    public async Task NewDedupeKey_Enqueues()
    {
        var (sut, logs) = Build(alreadyExists: false);

        var id = await sut.EnqueueAsync(
            "order.paid", "a@b.com", new Dictionary<string, string>(), correlationId: "o1",
            CancellationToken.None, dedupeKey: "order.paid:o1");

        id.Should().NotBe(Guid.Empty);
        logs.Received(1).Add(Arg.Any<EmailLog>());
    }
}
