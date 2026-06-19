using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Store.IntegrationTests.Infrastructure;

public abstract class IntegrationTestBase : IAsyncLifetime
{
    // Mirrors the API's JSON config: enums are serialized as strings. The
    // tests deserialize DTOs with the same options to keep parity.
    protected static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    protected PostgresFixture Postgres { get; }
    protected CustomWebApplicationFactory Factory { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;

    protected IntegrationTestBase(PostgresFixture postgres)
    {
        Postgres = postgres;
    }

    public Task InitializeAsync()
    {
        Factory = new CustomWebApplicationFactory(Postgres);
        Client = Factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        Factory.Dispose();
        return Task.CompletedTask;
    }

    protected void AsAdmin(Guid? userId = null) =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.AdminToken(userId));

    protected void AsCustomer(Guid userId, string? email = null) =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.CustomerToken(userId, email));

    /// <summary>Autentica como staff com um perfil específico (Support/Finance/Logistics/Auditor).</summary>
    protected void AsStaff(string adminRole, Guid? userId = null) =>
        Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AuthTokenHelper.StaffToken(adminRole, userId));

    protected void Anonymous() =>
        Client.DefaultRequestHeaders.Authorization = null;

    protected static string UniqueSlug(string prefix = "cat") =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(50, prefix.Length + 33)];

    protected static string UniqueSku(string prefix = "SKU") =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(32, prefix.Length + 25)].ToUpperInvariant();

    protected static string UniqueEmail(string prefix = "user") =>
        $"{prefix}-{Guid.NewGuid():N}@example.com";

    protected async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<IdWrapper>(JsonOptions);
        return payload!.Id;
    }

    protected async Task<Guid> ReadAddressIdAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<AddressIdWrapper>(JsonOptions);
        return payload!.AddressId;
    }

    protected async Task<Guid> CreateCategoryAsAdminAsync(string? slug = null)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsAdmin();
        try
        {
            var s = slug ?? UniqueSlug();
            var response = await Client.PostAsJsonAsync(
                "/api/categories", new { Name = "Categoria " + s, Slug = s });
            response.EnsureSuccessStatusCode();
            return await ReadIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task<Guid> CreateProductAsAdminAsync(
        Guid categoryId,
        string? sku = null,
        decimal price = 100m,
        int stock = 10)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsAdmin();
        try
        {
            var body = new
            {
                Name = "Produto " + Guid.NewGuid().ToString("N")[..8],
                Description = "descrição",
                Sku = sku ?? UniqueSku(),
                Price = price,
                Currency = "BRL",
                Stock = stock,
                CategoryId = categoryId,
            };
            var response = await Client.PostAsJsonAsync("/api/products", body);
            response.EnsureSuccessStatusCode();
            return await ReadIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task<Guid> RegisterCustomerAsync(string? email = null, string name = "Cliente Teste")
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        Anonymous();
        try
        {
            var response = await Client.PostAsJsonAsync(
                "/api/customers",
                new { Name = name, Email = email ?? UniqueEmail(), Phone = "11999999999" });
            response.EnsureSuccessStatusCode();
            return await ReadIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task<Guid> AddAddressAsync(Guid customerId, bool isPrimary = true, string zipCode = "01000-000")
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsCustomer(customerId);
        try
        {
            var body = new
            {
                Street = "Rua Teste",
                Number = "100",
                Complement = (string?)null,
                Neighborhood = "Centro",
                City = "São Paulo",
                State = "SP",
                ZipCode = zipCode,
                Country = "Brasil",
                IsPrimary = isPrimary,
            };
            var response = await Client.PostAsJsonAsync($"/api/customers/{customerId}/addresses", body);
            response.EnsureSuccessStatusCode();
            return await ReadAddressIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task<Guid> CreateCartAsCustomerAsync(Guid customerId)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsCustomer(customerId);
        try
        {
            var response = await Client.PostAsync("/api/carts", content: null);
            response.EnsureSuccessStatusCode();
            return await ReadIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task AddCartItemAsync(Guid customerId, Guid cartId, Guid productId, int quantity)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsCustomer(customerId);
        try
        {
            var response = await Client.PostAsJsonAsync(
                $"/api/carts/{cartId}/items", new { ProductId = productId, Quantity = quantity });
            response.EnsureSuccessStatusCode();
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    protected async Task<Guid> CreateOrderAsCustomerAsync(
        Guid customerId,
        Guid cartId,
        Guid shippingAddressId,
        string? couponCode = null)
    {
        var savedAuth = Client.DefaultRequestHeaders.Authorization;
        AsCustomer(customerId);
        try
        {
            var response = await Client.PostAsJsonAsync(
                "/api/orders",
                new { CartId = cartId, ShippingAddressId = shippingAddressId, CouponCode = couponCode });
            response.EnsureSuccessStatusCode();
            return await ReadIdAsync(response);
        }
        finally
        {
            Client.DefaultRequestHeaders.Authorization = savedAuth;
        }
    }

    private sealed record IdWrapper(Guid Id);
    private sealed record AddressIdWrapper(Guid AddressId);
}
