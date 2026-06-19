using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Store.Application.Carts.Dtos;
using Store.Application.Categories.Dtos;
using Store.Application.Customers.Dtos;
using Store.Application.Orders.Dtos;
using Store.Application.Payments.Dtos;
using Store.Application.Products.Dtos;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Infrastructure.Persistence;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class EndToEndFlowTests : IntegrationTestBase
{
    public EndToEndFlowTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task FullPurchaseFlow_FromCategoryToPaidOrder_PersistsInDatabase()
    {
        // 1. Admin cria categoria
        AsAdmin();
        var categorySlug = UniqueSlug("e2e");
        var categoryResponse = await Client.PostAsJsonAsync(
            "/api/categories",
            new { Name = "Eletrônicos E2E", Slug = categorySlug });
        categoryResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var categoryId = await ReadIdAsync(categoryResponse);

        // 2. Admin cria produto
        var sku = UniqueSku("E2E");
        var productResponse = await Client.PostAsJsonAsync("/api/products", new
        {
            Name = "Notebook E2E",
            Description = "Notebook usado no fluxo end-to-end.",
            Sku = sku,
            Price = 250m,
            Currency = "BRL",
            Stock = 5,
            CategoryId = categoryId,
        });
        productResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var productId = await ReadIdAsync(productResponse);

        // 3. Anônimo cria customer (registro)
        Anonymous();
        var email = UniqueEmail("e2e");
        var customerResponse = await Client.PostAsJsonAsync(
            "/api/customers",
            new { Name = "Cliente E2E", Email = email, Phone = "11999999999" });
        customerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var customerId = await ReadIdAsync(customerResponse);

        // 4. Customer adiciona endereço
        AsCustomer(customerId);
        var addressResponse = await Client.PostAsJsonAsync(
            $"/api/customers/{customerId}/addresses",
            new
            {
                Street = "Rua E2E",
                Number = "42",
                Complement = (string?)null,
                Neighborhood = "Centro",
                City = "São Paulo",
                State = "SP",
                ZipCode = "01000-000",
                Country = "Brasil",
                IsPrimary = true,
            });
        addressResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var addressId = (await addressResponse.Content.ReadFromJsonAsync<AddressIdPayload>(JsonOptions))!.AddressId;

        // 5. Customer cria carrinho
        var cartResponse = await Client.PostAsync("/api/carts", content: null);
        cartResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var cartId = await ReadIdAsync(cartResponse);

        // 6. Customer adiciona item ao carrinho
        var addItemResponse = await Client.PostAsJsonAsync(
            $"/api/carts/{cartId}/items",
            new { ProductId = productId, Quantity = 2 });
        addItemResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cartDto = await Client.GetFromJsonAsync<CartDto>($"/api/carts/{cartId}", JsonOptions);
        cartDto!.Items.Should().ContainSingle();
        cartDto.Total.Amount.Should().Be(500m);

        // 7. Customer fecha o pedido
        var orderResponse = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });
        orderResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = await ReadIdAsync(orderResponse);

        var orderDto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        orderDto!.CustomerId.Should().Be(customerId);
        orderDto.Status.Should().Be(OrderStatus.Created);

        // 8. Customer cria pagamento via Pix (não passa pelo vault → Pending).
        var paymentResponse = await Client.PostAsJsonAsync("/api/payments", new
        {
            OrderId = orderId,
            Method = "Pix",
        });
        paymentResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var paymentId = await ReadIdAsync(paymentResponse);

        // 9. Admin aprova pagamento
        AsAdmin();
        var approve = await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", content: null);
        approve.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var paymentDto = await Client.GetFromJsonAsync<PaymentDto>($"/api/payments/{paymentId}", JsonOptions);
        paymentDto!.Status.Should().Be(PaymentStatus.Approved);

        var paidOrderDto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        paidOrderDto!.Status.Should().Be(OrderStatus.Paid);

        // 10. Persistência: lê direto do banco via DbContext da Factory
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();

        var categoryRow = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId);
        categoryRow.Should().NotBeNull();
        categoryRow!.Slug.Should().Be(categorySlug);

        var productRow = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
        productRow.Should().NotBeNull();
        productRow!.Stock.Should().Be(3, "checkout decrementa o estoque em 2");

        var customerRow = await db.Customers
            .AsNoTracking()
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(c => c.Id == customerId);
        customerRow.Should().NotBeNull();
        customerRow!.Email.Value.Should().Be(email);
        customerRow.Addresses.Should().ContainSingle(a => a.Id == addressId);

        var cartRow = await db.Carts.AsNoTracking().Include(c => c.Items).FirstOrDefaultAsync(c => c.Id == cartId);
        cartRow.Should().NotBeNull();
        cartRow!.Items.Should().BeEmpty("carrinho deve ser esvaziado após criação do pedido");

        var orderRow = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        orderRow.Should().NotBeNull();
        orderRow!.Status.Should().Be(OrderStatus.Paid);
        orderRow.Items.Should().ContainSingle();

        var paymentRow = await db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId);
        paymentRow.Should().NotBeNull();
        paymentRow!.Status.Should().Be(PaymentStatus.Approved);
        paymentRow.OrderId.Should().Be(orderId);

        // 11. Sanity em queries de leitura: customer enxerga sua categoria/produto criados
        Anonymous();
        var catDto = await Client.GetFromJsonAsync<CategoryDto>($"/api/categories/{categorySlug}", JsonOptions);
        catDto!.Id.Should().Be(categoryId);

        var prodDto = await Client.GetFromJsonAsync<ProductDto>($"/api/products/{productId}", JsonOptions);
        prodDto!.Sku.Should().Be(sku);
        prodDto.Stock.Should().Be(3);
    }

    private sealed record AddressIdPayload(Guid AddressId);
}
