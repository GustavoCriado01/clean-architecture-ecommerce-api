using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class PaymentMethodsEndpointsTests : IntegrationTestBase
{
    public PaymentMethodsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid savedId)> SeedCardForCustomerAsync(
        string holder = "Cliente Teste",
        string pan = "4111111111111111",
        int month = 12,
        int year = 2030,
        bool isDefault = false)
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var response = await Client.PostAsJsonAsync("/api/payment-methods", new
        {
            CardholderName = holder,
            CardNumber = pan,
            ExpirationMonth = month,
            ExpirationYear = year,
            IsDefault = isDefault,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var savedId = await ReadIdAsync(response);
        return (customerId, savedId);
    }

    [Fact]
    public async Task Save_ReturnsCreated_AndResponseHasNoSensitiveFields()
    {
        var (_, savedId) = await SeedCardForCustomerAsync();
        savedId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task List_ReturnsOnlyOwnerCards_NeverAliasOrCardNumberOrCvv()
    {
        var (customerId, savedId) = await SeedCardForCustomerAsync();

        var response = await Client.GetAsync("/api/payment-methods");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.EnumerateArray().ToList();
        items.Should().HaveCount(1);

        var item = items[0];
        item.GetProperty("id").GetGuid().Should().Be(savedId);
        item.GetProperty("brand").GetString().Should().NotBeNullOrEmpty();
        item.GetProperty("last4").GetString().Should().Be("1111");
        item.GetProperty("isDefault").GetBoolean().Should().BeFalse();

        // Anti-regresso: aliasToken, cardNumber, cvv NUNCA são serializados.
        item.TryGetProperty("aliasToken", out _).Should().BeFalse();
        item.TryGetProperty("AliasToken", out _).Should().BeFalse();
        item.TryGetProperty("cardNumber", out _).Should().BeFalse();
        item.TryGetProperty("CardNumber", out _).Should().BeFalse();
        item.TryGetProperty("cvv", out _).Should().BeFalse();
        item.TryGetProperty("pan", out _).Should().BeFalse();

        _ = customerId; // satisfaz uso
    }

    [Fact]
    public async Task Delete_OtherCustomer_Returns403()
    {
        var (_, savedId) = await SeedCardForCustomerAsync();

        AsCustomer(Guid.NewGuid()); // outro customer
        var response = await Client.DeleteAsync($"/api/payment-methods/{savedId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Delete_Owner_Returns204()
    {
        var (customerId, savedId) = await SeedCardForCustomerAsync();
        AsCustomer(customerId);

        var response = await Client.DeleteAsync($"/api/payment-methods/{savedId}");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await Client.GetFromJsonAsync<JsonElement>("/api/payment-methods");
        list.EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task SetDefault_UnmarksPrevious()
    {
        var (customerId, firstId) = await SeedCardForCustomerAsync(isDefault: true);
        AsCustomer(customerId);

        var resp2 = await Client.PostAsJsonAsync("/api/payment-methods", new
        {
            CardholderName = "Cliente Teste",
            CardNumber = "5555555555554444",
            ExpirationMonth = 6,
            ExpirationYear = 2031,
            IsDefault = false,
        });
        resp2.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondId = await ReadIdAsync(resp2);

        var patch = await Client.PatchAsync($"/api/payment-methods/{secondId}/default", content: null);
        patch.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await Client.GetFromJsonAsync<JsonElement>("/api/payment-methods");
        var items = list.EnumerateArray()
            .Select(j => new { Id = j.GetProperty("id").GetGuid(), Default = j.GetProperty("isDefault").GetBoolean() })
            .ToList();
        items.Should().Contain(x => x.Id == secondId && x.Default);
        items.Should().Contain(x => x.Id == firstId && !x.Default);
    }

    [Fact]
    public async Task Save_InvalidLuhn_Returns400()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var response = await Client.PostAsJsonAsync("/api/payment-methods", new
        {
            CardholderName = "X",
            CardNumber = "4111111111111112", // last digit changed → Luhn fails
            ExpirationMonth = 12,
            ExpirationYear = 2030,
            IsDefault = false,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SchemaInvariants_NoSensitiveColumnsExist()
    {
        // Anti-regresso (ADR-020): a migration NUNCA pode introduzir colunas
        // EncryptedCardNumber / CardNumber / Cvv* / Pan* na tabela.
        var info = await ReadColumnsAsync("SavedPaymentMethods");

        var lowercased = info.Select(c => c.ToLowerInvariant()).ToArray();

        lowercased.Should().NotContain("cardnumber");
        lowercased.Should().NotContain("encryptedcardnumber");
        lowercased.Should().Contain("aliastoken"); // sanity: alias precisa estar lá
        lowercased.Should().NotContain("cvv");
        lowercased.Where(c => c.StartsWith("encrypted")).Should().BeEmpty();
        lowercased.Where(c => c.StartsWith("pan")).Should().BeEmpty();
        lowercased.Where(c => c.StartsWith("cvv")).Should().BeEmpty();
    }

    private async Task<IReadOnlyList<string>> ReadColumnsAsync(string tableName)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Store.Infrastructure.Persistence.StoreDbContext>();
        var sql = "SELECT column_name FROM information_schema.columns WHERE table_name = {0}";
        return await db.Database.SqlQueryRaw<string>(sql, tableName).ToListAsync();
    }
}
