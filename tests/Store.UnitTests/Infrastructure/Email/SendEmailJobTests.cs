using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Emails;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

public sealed class SendEmailJobTests
{
    private static readonly DateTime Now = new(2026, 5, 29, 12, 0, 0, DateTimeKind.Utc);

    private sealed class Harness
    {
        public IEmailLogRepository Logs { get; } = Substitute.For<IEmailLogRepository>();
        public IEmailTemplateRepository Templates { get; } = Substitute.For<IEmailTemplateRepository>();
        public IEmailProvider Provider { get; } = Substitute.For<IEmailProvider>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();

        public Harness()
        {
            Provider.Name.Returns("Fake");
        }

        public SendEmailJob Build()
        {
            var clock = Substitute.For<IDateTimeProvider>();
            clock.UtcNow.Returns(Now);
            var composer = new HtmlEmailComposer(clock);
            var branding = Substitute.For<IStoreBrandingProvider>();
            branding.GetEffectiveAsync(Arg.Any<CancellationToken>())
                .Returns(new Store.Application.Notifications.StoreBrandingOptions());
            return new SendEmailJob(
                Logs, Templates, new EmailTemplateRenderer(), composer, branding, Provider, Uow, clock,
                NullLogger<SendEmailJob>.Instance);
        }

        public EmailLog SeedLog(string templateKey = "customer.order.created", string? payload = null)
        {
            var model = payload ?? JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["customerName"] = "Ana",
                ["orderNumber"] = "ORD-1",
            });
            var log = new EmailLog(templateKey, "ana@example.com", model, Now);
            Logs.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
            return log;
        }

        public void SeedTemplate(string key)
        {
            var t = new EmailTemplate(
                key, "Pedido", "Pedido {orderNumber}",
                "<p>Olá {customerName}, pedido {orderNumber}</p>",
                "Olá {customerName}, pedido {orderNumber}", Now);
            Templates.GetByKeyAsync(key, Arg.Any<CancellationToken>()).Returns(t);
        }
    }

    [Fact]
    public async Task SendEmailAsync_Success_MarksSent_WithMessageId()
    {
        var h = new Harness();
        var log = h.SeedLog();
        h.SeedTemplate("customer.order.created");
        h.Provider.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(EmailSendResult.Ok("provider-id-1"));

        await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        log.Status.Should().Be(EmailStatus.Sent);
        log.ProviderMessageId.Should().Be("provider-id-1");
        log.SentAt.Should().Be(Now);
        await h.Uow.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendEmailAsync_RendersTemplateWithPlaceholders()
    {
        var h = new Harness();
        var log = h.SeedLog();
        h.SeedTemplate("customer.order.created");
        EmailMessage? sent = null;
        h.Provider.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(ci => { sent = ci.Arg<EmailMessage>(); return EmailSendResult.Ok("x"); });

        await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        sent!.Subject.Should().Be("Pedido ORD-1");
        // O HTML agora é envolvido pelo layout mestre white-label.
        sent.Html.Should().Contain("<p>Olá Ana, pedido ORD-1</p>");
        sent.Html.Should().Contain("Sua Loja"); // marca default (fallback)
        sent.Html.Should().StartWith("<!DOCTYPE html>");
        sent.Text.Should().Contain("Olá Ana, pedido ORD-1");
    }

    [Fact]
    public async Task SendEmailAsync_PermanentFailure_MarksFailed()
    {
        var h = new Harness();
        var log = h.SeedLog();
        h.SeedTemplate("customer.order.created");
        h.Provider.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(EmailSendResult.Permanent("422 invalid"));

        await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        log.Status.Should().Be(EmailStatus.Failed);
        log.ErrorMessage.Should().Contain("422");
        log.FailedAt.Should().Be(Now);
    }

    [Fact]
    public async Task SendEmailAsync_TransientFailure_Throws_AndStaysPending()
    {
        var h = new Harness();
        var log = h.SeedLog();
        h.SeedTemplate("customer.order.created");
        h.Provider.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(EmailSendResult.Transient("500"));

        var act = async () => await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        log.Status.Should().Be(EmailStatus.Pending);
        log.RetryCount.Should().Be(1);
    }

    [Fact]
    public async Task SendEmailAsync_TemplateMissing_MarksFailed_NoSend()
    {
        var h = new Harness();
        var log = h.SeedLog("customer.order.created");
        // sem SeedTemplate → template nulo

        await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        log.Status.Should().Be(EmailStatus.Failed);
        await h.Provider.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendEmailAsync_AlreadySent_IsIdempotent()
    {
        var h = new Harness();
        var log = h.SeedLog();
        log.Describe("s", "Fake");
        log.MarkSent("prev-id", Now);

        await h.Build().SendEmailAsync(log.Id, null, CancellationToken.None);

        await h.Provider.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        log.ProviderMessageId.Should().Be("prev-id");
    }
}
