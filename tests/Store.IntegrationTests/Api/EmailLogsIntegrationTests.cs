using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Domain.Emails;
using Store.Infrastructure.Email;
using Store.Infrastructure.Persistence;

namespace Store.IntegrationTests.Api;

/// <summary>
/// Valida o pipeline de e-mail assíncrono: cada gatilho cria um EmailLog
/// Pending; o SendEmailJob (provider Fake em testes) processa para Sent.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class EmailLogsIntegrationTests : IntegrationTestBase
{
    public EmailLogsIntegrationTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<List<EmailLog>> EmailLogsForAsync(string toEmail)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        return await db.EmailLogs
            .Where(l => l.ToEmail == toEmail)
            .AsNoTracking()
            .ToListAsync();
    }

    [Fact]
    public async Task Register_CreatesPendingConfirmationEmailLog()
    {
        Anonymous();
        var email = UniqueEmail("reg");

        var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Ana Cliente",
            Email = email,
            Phone = "11999999999",
            Password = "Senha123!",
            ConfirmPassword = "Senha123!",
            AcceptedTerms = true,
        });
        response.EnsureSuccessStatusCode();

        var logs = await EmailLogsForAsync(email);
        logs.Should().ContainSingle(l =>
            l.TemplateKey == "customer.account.email_confirmation"
            && l.Status == EmailStatus.Pending);
    }

    [Fact]
    public async Task ForgotPassword_CreatesPendingResetEmailLog()
    {
        Anonymous();
        var email = UniqueEmail("forgot");

        (await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Bruno Cliente",
            Email = email,
            Phone = "11988887777",
            Password = "Senha123!",
            ConfirmPassword = "Senha123!",
            AcceptedTerms = true,
        })).EnsureSuccessStatusCode();

        (await Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = email }))
            .EnsureSuccessStatusCode();

        var logs = await EmailLogsForAsync(email);
        logs.Should().Contain(l =>
            l.TemplateKey == "customer.account.password_reset"
            && l.Status == EmailStatus.Pending);
    }

    [Fact]
    public async Task OrderCreated_CreatesPendingOrderEmailLog()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 50m, stock: 5);
        var customerEmail = UniqueEmail("buyer");
        var customerId = await RegisterCustomerAsync(customerEmail);
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, 1);

        await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        var logs = await EmailLogsForAsync(customerEmail);
        logs.Should().Contain(l =>
            l.TemplateKey == "customer.order.created"
            && l.Status == EmailStatus.Pending);
    }

    [Fact]
    public async Task SendEmailJob_WithFakeProvider_MarksLogSent()
    {
        // Arrange: cria um EmailLog Pending direto no banco (template já foi
        // semeado no startup pelo EmailTemplateSeedHostedService).
        var to = UniqueEmail("worker");
        Guid logId;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
            var log = new EmailLog(
                "customer.order.created", to,
                "{\"customerName\":\"Ana\",\"orderNumber\":\"ORD-9\"}",
                DateTime.UtcNow);
            logId = log.Id;
            db.EmailLogs.Add(log);
            await db.SaveChangesAsync();
        }

        // Act: roda o job como o Worker faria (provider Fake em testes).
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<SendEmailJob>();
            await job.SendEmailAsync(logId, null, CancellationToken.None);
        }

        // Assert
        var logs = await EmailLogsForAsync(to);
        logs.Should().ContainSingle()
            .Which.Status.Should().Be(EmailStatus.Sent);
        logs[0].ProviderMessageId.Should().NotBeNullOrEmpty();
    }
}
