using System.Net;
using System.Net.Http.Json;
using Store.Application.Privacy.Dtos;
using Store.IntegrationTests.Infrastructure;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class DataPrivacyEndpointsTests : IntegrationTestBase
{
    public DataPrivacyEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private sealed record RegisterResult(Guid UserId, string Email, bool EmailConfirmationRequired);

    private async Task<(Guid id, string email, string password)> RegisterWithPasswordAsync()
    {
        Anonymous();
        var email = UniqueEmail();
        const string password = "Senha123!";
        var resp = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            Name = "Cliente LGPD",
            Email = email,
            Phone = "11999999999",
            Password = password,
            ConfirmPassword = password,
            AcceptedTerms = true,
            AcceptsMarketing = false,
        });
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await resp.Content.ReadFromJsonAsync<RegisterResult>(JsonOptions);
        return (body!.UserId, email, password);
    }

    [Fact]
    public async Task Overview_ReflectsConsents_AndMarketingToggle()
    {
        var (id, _, _) = await RegisterWithPasswordAsync();
        AsCustomer(id);

        var overview = await Client.GetFromJsonAsync<PrivacyOverviewDto>("/api/account/privacy", JsonOptions);
        overview!.TermsAcceptedAt.Should().NotBeNull();
        overview.AcceptsMarketingEmails.Should().BeFalse(); // opt-in não marcado no cadastro

        (await Client.PutAsJsonAsync("/api/account/privacy/marketing-consent", new { Accepts = true }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await Client.GetFromJsonAsync<PrivacyOverviewDto>("/api/account/privacy", JsonOptions);
        after!.AcceptsMarketingEmails.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteRequest_WrongPhrase_Returns409()
    {
        var (id, _, _) = await RegisterWithPasswordAsync();
        AsCustomer(id);

        var resp = await Client.PostAsJsonAsync(
            "/api/account/privacy/delete-request", new { ConfirmationPhrase = "apagar" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resp.Content.ReadAsStringAsync()).Should().Contain("confirmation_required");
    }

    [Fact]
    public async Task DeleteRequest_ThenAdminApprove_AnonymizesAndBlocksLogin()
    {
        var (id, email, password) = await RegisterWithPasswordAsync();
        AsCustomer(id);

        var create = await Client.PostAsJsonAsync(
            "/api/account/privacy/delete-request", new { ConfirmationPhrase = "EXCLUIR MINHA CONTA" });
        create.StatusCode.Should().Be(HttpStatusCode.OK);
        var requestId = await ReadIdAsync(create);

        // Admin aprova → anonimiza.
        AsAdmin();
        (await Client.PostAsJsonAsync($"/api/admin/data-privacy-requests/{requestId}/approve", new { Notes = (string?)null }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var detail = await Client.GetFromJsonAsync<DataPrivacyRequestDto>(
            $"/api/admin/data-privacy-requests/{requestId}", JsonOptions);
        detail!.Status.Should().Be("Completed");
        detail.CustomerIsAnonymized.Should().BeTrue();

        // Login com as credenciais originais agora falha (conta anonimizada).
        Anonymous();
        var login = await Client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        login.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeleteRequest_AdminReject_RequiresReason()
    {
        var (id, _, _) = await RegisterWithPasswordAsync();
        AsCustomer(id);
        var create = await Client.PostAsJsonAsync(
            "/api/account/privacy/delete-request", new { ConfirmationPhrase = "EXCLUIR MINHA CONTA" });
        var requestId = await ReadIdAsync(create);

        AsAdmin();
        var reject = await Client.PostAsJsonAsync(
            $"/api/admin/data-privacy-requests/{requestId}/reject", new { Reason = "" });
        reject.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AdminEndpoint_AsCustomer_Returns403()
    {
        var id = await RegisterCustomerAsync();
        AsCustomer(id);

        var resp = await Client.GetAsync("/api/admin/data-privacy-requests");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
