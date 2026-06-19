using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class CouponsEndpointsTests : IntegrationTestBase
{
    public CouponsEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private static string UniqueCode(string prefix) =>
        $"{prefix}{Guid.NewGuid():N}".Substring(0, Math.Min(50, prefix.Length + 8)).ToUpperInvariant();

    [Fact]
    public async Task PostCoupon_Admin_Returns201()
    {
        AsAdmin();
        var code = UniqueCode("PROMO");
        var response = await Client.PostAsJsonAsync("/api/coupons", new
        {
            Code = code,
            Type = 1, // Percentage // Percentage
            Value = 10m,
            Description = "Cupom de teste",
            MaxUses = 50,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task PostCoupon_Customer_Returns403()
    {
        AsCustomer(Guid.NewGuid());
        var response = await Client.PostAsJsonAsync("/api/coupons", new
        {
            Code = UniqueCode("CUST"),
            Type = 1, // Percentage
            Value = 5m,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetCoupons_Admin_ReturnsPaged()
    {
        AsAdmin();
        var code = UniqueCode("LIST");
        var postResp = await Client.PostAsJsonAsync("/api/coupons", new { Code = code, Type = 1, Value = 5m });
        postResp.EnsureSuccessStatusCode();

        var response = await Client.GetAsync($"/api/coupons?code={code}");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<CouponSearchBody>(JsonOptions);
        body!.Data.Should().NotBeEmpty();
        body.Data.Should().Contain(c => c.Code == code);
    }

    [Fact]
    public async Task ActivateDeactivate_AreIdempotent()
    {
        AsAdmin();
        var code = UniqueCode("ACT");
        var post = await Client.PostAsJsonAsync("/api/coupons", new { Code = code, Type = 1, Value = 5m });
        var id = await ReadIdAsync(post);

        // Já criado ativo: ativar de novo é noop.
        (await Client.PatchAsync($"/api/coupons/{id}/activate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Desativar.
        (await Client.PatchAsync($"/api/coupons/{id}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Desativar de novo: noop.
        (await Client.PatchAsync($"/api/coupons/{id}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task PostCoupon_InvalidCode_Returns400()
    {
        AsAdmin();
        var response = await Client.PostAsJsonAsync("/api/coupons", new
        {
            Code = "ab", // muito curto
            Type = 1, // Percentage
            Value = 10m,
        });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private sealed record CouponSearchBody(IReadOnlyList<CouponBody> Data, int Page, int Total);
    private sealed record CouponBody(Guid Id, string Code, bool IsActive);
}
