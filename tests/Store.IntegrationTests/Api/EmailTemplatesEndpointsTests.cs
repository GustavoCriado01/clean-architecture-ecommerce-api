using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Auth.Dtos;
using Store.Application.Emails.Dtos;
using Store.Domain.Emails;
using Store.Infrastructure.Persistence;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class EmailTemplatesEndpointsTests : IntegrationTestBase
{
    public EmailTemplatesEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<Guid> RegisterCustomerAsync(string email)
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Ana Teste",
            Email = email,
            Phone = "11999999999",
            Password = "Senha123!",
            ConfirmPassword = "Senha123!",
            AcceptedTerms = true,
        });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<RegisterResultDto>(JsonOptions);
        return result!.UserId;
    }

    [Fact]
    public async Task List_Admin_ReturnsActiveTemplates()
    {
        AsAdmin();
        var list = await Client.GetFromJsonAsync<List<EmailTemplateSummaryDto>>("/api/email-templates", JsonOptions);

        list.Should().NotBeNull();
        list!.Should().Contain(t => t.Key == "customer.order.created");
        list.Should().OnlyContain(t => !string.IsNullOrWhiteSpace(t.Name));
    }

    [Fact]
    public async Task TestSend_Admin_EnqueuesEmailLog_ForCustomer()
    {
        var email = UniqueEmail("testsend");
        var customerId = await RegisterCustomerAsync(email);

        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/email-templates/test-send", new
        {
            TemplateKey = "customer.order.created",
            CustomerId = customerId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<SendTestEmailResultDto>(JsonOptions);
        result!.To.Should().Be(email);
        result.TemplateKey.Should().Be("customer.order.created");

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        var log = await db.EmailLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == result.EmailLogId);
        log.Should().NotBeNull();
        log!.ToEmail.Should().Be(email);
        log.TemplateKey.Should().Be("customer.order.created");
        log.CorrelationId.Should().Be("test-send");
    }

    [Fact]
    public async Task TestSend_UnknownTemplate_Returns404()
    {
        var customerId = await RegisterCustomerAsync(UniqueEmail("unknown-tpl"));
        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/email-templates/test-send", new
        {
            TemplateKey = "does.not.exist",
            CustomerId = customerId,
        });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TestSend_UnknownCustomer_Returns404()
    {
        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/email-templates/test-send", new
        {
            TemplateKey = "customer.order.created",
            CustomerId = Guid.NewGuid(),
        });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_Anonymous_IsRejected()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/email-templates");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }
}
