using System.Net;
using System.Net.Http.Json;
using Store.Application.Customers.Dtos;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class CustomersEndpointsTests : IntegrationTestBase
{
    public CustomersEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task RegisterCustomer_Anonymous_Returns201()
    {
        Anonymous();
        var email = UniqueEmail("reg");
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Ana Silva", Email = email });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ReadIdAsync(response);
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task RegisterCustomer_DuplicateEmail_Returns400()
    {
        var email = UniqueEmail("dup");
        await RegisterCustomerAsync(email);

        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Outro Nome", Email = email });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task RegisterCustomer_InvalidEmail_Returns400ValidationProblem()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Ana", Email = "nao-eh-email" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Email");
    }

    [Fact]
    public async Task GetCustomerById_Self_Returns200()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(customerId);
    }

    [Fact]
    public async Task GetCustomerById_OtherUser_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(Guid.NewGuid());

        var response = await Client.GetAsync($"/api/customers/{customerId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetCustomerById_Admin_Returns200()
    {
        var customerId = await RegisterCustomerAsync();
        AsAdmin();

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Id.Should().Be(customerId);
    }

    [Fact]
    public async Task PutCustomer_Self_UpdatesNameAndEmail()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(customerId);

        var newEmail = UniqueEmail("upd");
        var response = await Client.PutAsJsonAsync(
            $"/api/customers/{customerId}",
            new { Name = "Novo Nome", Email = newEmail });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Name.Should().Be("Novo Nome");
        dto.Email.Should().Be(newEmail);
    }

    [Fact]
    public async Task AddAddress_Self_Returns201AndPersists()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        addressId.Should().NotBeEmpty();

        AsCustomer(customerId);
        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Addresses.Should().ContainSingle(a => a.Id == addressId && a.IsPrimary);
    }

    [Fact]
    public async Task AddAddress_OtherUser_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        AsCustomer(Guid.NewGuid());

        var response = await Client.PostAsJsonAsync(
            $"/api/customers/{customerId}/addresses",
            new
            {
                Street = "x",
                Number = "1",
                Complement = (string?)null,
                Neighborhood = "x",
                City = "x",
                State = "x",
                ZipCode = "01000-000",
                Country = "Brasil",
                IsPrimary = true,
            });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SetMainAddress_TogglesPrimary()
    {
        var customerId = await RegisterCustomerAsync();
        var first = await AddAddressAsync(customerId, isPrimary: true);
        var second = await AddAddressAsync(customerId, isPrimary: false);

        AsCustomer(customerId);
        var response = await Client.PatchAsync($"/api/customers/{customerId}/addresses/{second}/main", null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Addresses.Single(a => a.Id == first).IsPrimary.Should().BeFalse();
        dto.Addresses.Single(a => a.Id == second).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task LookupAddressByZipCode_Known_ReturnsAddressDto()
    {
        Anonymous();
        var dto = await Client.GetFromJsonAsync<AddressDto>("/api/addresses/zipcode/01000-000", JsonOptions);
        dto.Should().NotBeNull();
        dto!.ZipCode.Should().Be("01000-000");
        dto.City.Should().Be("São Paulo");
        dto.State.Should().Be("SP");
    }

    [Fact]
    public async Task LookupAddressByZipCode_Unknown_Returns404()
    {
        Anonymous();
        var response = await Client.GetAsync("/api/addresses/zipcode/99999-999");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
