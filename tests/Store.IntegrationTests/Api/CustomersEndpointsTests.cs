using System.Net;
using System.Net.Http.Json;
using Store.Api.Common;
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
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Ana Silva", Email = email, Phone = "11999999999" });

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
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Outro Nome", Email = email, Phone = "11999999999" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task RegisterCustomer_WithoutPhone_Returns201()
    {
        // Débito técnico: telefone passou a ser OPCIONAL. Cadastro sem telefone é válido.
        Anonymous();
        var response = await Client.PostAsJsonAsync(
            "/api/customers",
            new { Name = "Ana", Email = UniqueEmail("nophone") });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = await ReadIdAsync(response);
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task RegisterCustomer_InvalidPhone_Returns400()
    {
        // Opcional ≠ inválido: se informado, o formato ainda é validado.
        Anonymous();
        var response = await Client.PostAsJsonAsync(
            "/api/customers",
            new { Name = "Ana", Email = UniqueEmail("badphone"), Phone = "123" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Phone");
    }

    [Fact]
    public async Task RegisterCustomer_InvalidEmail_Returns400ValidationProblem()
    {
        Anonymous();
        var response = await Client.PostAsJsonAsync("/api/customers", new { Name = "Ana", Email = "nao-eh-email", Phone = "11999999999" });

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
            new { Name = "Novo Nome", Email = newEmail, Phone = "11988887777" });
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

    private static object AddressBody(string street, string number = "1", bool isPrimary = true) => new
    {
        Street = street,
        Number = number,
        Complement = (string?)null,
        Neighborhood = "Centro",
        City = "São Paulo",
        State = "SP",
        ZipCode = "01000-000",
        Country = "Brasil",
        IsPrimary = isPrimary,
    };

    [Fact]
    public async Task UpdateAddress_Self_ChangesValue()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId, isPrimary: true);

        AsCustomer(customerId);
        var put = await Client.PutAsJsonAsync(
            $"/api/customers/{customerId}/addresses/{addressId}", AddressBody("Rua Atualizada", "999"));
        put.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        var addr = dto!.Addresses.Single(a => a.Id == addressId);
        addr.Address.Street.Should().Be("Rua Atualizada");
        addr.Address.Number.Should().Be("999");
        addr.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateAddress_OtherUser_Returns403()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);

        AsCustomer(Guid.NewGuid());
        var put = await Client.PutAsJsonAsync(
            $"/api/customers/{customerId}/addresses/{addressId}", AddressBody("Rua X"));
        put.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RemoveAddress_Self_Deletes()
    {
        var customerId = await RegisterCustomerAsync();
        var first = await AddAddressAsync(customerId, isPrimary: true);
        var second = await AddAddressAsync(customerId, isPrimary: false);

        AsCustomer(customerId);
        var del = await Client.DeleteAsync($"/api/customers/{customerId}/addresses/{second}");
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Addresses.Should().ContainSingle(a => a.Id == first);
    }

    [Fact]
    public async Task RemoveAddress_Primary_PromotesAnother()
    {
        var customerId = await RegisterCustomerAsync();
        var primary = await AddAddressAsync(customerId, isPrimary: true);
        var other = await AddAddressAsync(customerId, isPrimary: false);

        AsCustomer(customerId);
        (await Client.DeleteAsync($"/api/customers/{customerId}/addresses/{primary}"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<CustomerDto>($"/api/customers/{customerId}", JsonOptions);
        dto!.Addresses.Single(a => a.Id == other).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task RemoveAddress_Admin_CanDeleteAnyCustomer()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);

        AsAdmin();
        var del = await Client.DeleteAsync($"/api/customers/{customerId}/addresses/{addressId}");
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);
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

    // ---- Phase 12: SearchCustomers retorna OrdersCount + email LIKE ---------

    [Fact]
    public async Task SearchCustomers_Admin_ReturnsOrdersCount()
    {
        // Seed: cria 1 cliente com 1 pedido.
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 100m, stock: 5);
        var uniqueEmail = UniqueEmail("ph12-search");
        var customerId = await RegisterCustomerAsync(uniqueEmail);
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, 1);
        await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var list = await Client.GetFromJsonAsync<PagedResponse<CustomerSummaryDto>>(
            $"/api/customers?search={Uri.EscapeDataString(uniqueEmail)}", JsonOptions);

        list!.Data.Should().ContainSingle(c => c.Id == customerId);
        list.Data.Single(c => c.Id == customerId).OrdersCount.Should().Be(1);
    }

    [Fact]
    public async Task SearchCustomers_PartialEmail_NowMatches()
    {
        // Phase 12: email search becomes ILIKE (partial), same as name.
        var uniqueEmail = UniqueEmail("ph12-partial");
        var customerId = await RegisterCustomerAsync(uniqueEmail);

        AsAdmin();
        // Use only a fragment from the local-part; pre-Phase-12 this returned 0.
        var fragment = uniqueEmail.Split('@')[0][..10];
        var list = await Client.GetFromJsonAsync<PagedResponse<CustomerSummaryDto>>(
            $"/api/customers?search={fragment}", JsonOptions);

        list!.Data.Should().Contain(c => c.Id == customerId);
    }
}
