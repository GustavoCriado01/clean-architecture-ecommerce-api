using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Store.Api.Common;
using Store.Application.Invoices.Dtos;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class InvoicesEndpointsTests : IntegrationTestBase
{
    public InvoicesEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid orderId)> SeedOrderAsync()
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: 100m, stock: 5);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 1);
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);
        return (customerId, orderId);
    }

    private static MultipartFormDataContent InvoiceForm(
        Guid? orderId, string number, string key, bool cancelled = false, byte[]? pdf = null)
    {
        var form = new MultipartFormDataContent();
        if (orderId.HasValue) form.Add(new StringContent(orderId.Value.ToString()), "OrderId");
        form.Add(new StringContent(number), "InvoiceNumber");
        form.Add(new StringContent(key), "InvoiceKey");
        form.Add(new StringContent(cancelled ? "true" : "false"), "IsCancelled");
        if (pdf is not null)
        {
            var file = new ByteArrayContent(pdf);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(file, "Pdf", "nota.pdf");
        }
        return form;
    }

    [Fact]
    public async Task Post_Anonymous_Returns401()
    {
        Anonymous();
        var response = await Client.PostAsync("/api/invoices", InvoiceForm(Guid.NewGuid(), "NF-1", "K"));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Post_AsCustomer_Returns403()
    {
        var (customerId, orderId) = await SeedOrderAsync();
        AsCustomer(customerId);
        var response = await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-1", "K"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_Get_Search_AsAdmin_Works()
    {
        var (_, orderId) = await SeedOrderAsync();
        AsAdmin();

        var unique = $"NF-{Guid.NewGuid():N}"[..12];
        var create = await Client.PostAsync("/api/invoices", InvoiceForm(orderId, unique, "KEY-44-DIGITS"));
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await create.Content.ReadFromJsonAsync<OrderInvoiceDto>(JsonOptions);
        dto!.InvoiceNumber.Should().Be(unique);
        dto.OrderId.Should().Be(orderId);

        var byId = await Client.GetFromJsonAsync<OrderInvoiceDto>($"/api/invoices/{dto.Id}", JsonOptions);
        byId!.Id.Should().Be(dto.Id);

        var search = await Client.GetFromJsonAsync<PagedResponse<OrderInvoiceSummaryDto>>(
            $"/api/invoices?invoiceNumber={unique}", JsonOptions);
        search!.Data.Should().Contain(i => i.Id == dto.Id);
    }

    [Fact]
    public async Task Create_DuplicateForOrder_Returns400Or409()
    {
        var (_, orderId) = await SeedOrderAsync();
        AsAdmin();
        (await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-A", "K1"))).EnsureSuccessStatusCode();

        var second = await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-B", "K2"));
        ((int)second.StatusCode).Should().BeOneOf(400, 409);
    }

    [Fact]
    public async Task Create_WithPdf_StoresDownloadUrl()
    {
        var (_, orderId) = await SeedOrderAsync();
        AsAdmin();
        var pdf = Encoding.UTF8.GetBytes("%PDF-1.4 fake");
        var create = await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-PDF", "K", pdf: pdf));
        create.EnsureSuccessStatusCode();
        var dto = await create.Content.ReadFromJsonAsync<OrderInvoiceDto>(JsonOptions);
        dto!.InvoiceFileUrl.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Update_And_Delete_Work()
    {
        var (_, orderId) = await SeedOrderAsync();
        AsAdmin();
        var create = await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-OLD", "K"));
        var dto = await create.Content.ReadFromJsonAsync<OrderInvoiceDto>(JsonOptions);

        var update = await Client.PutAsync($"/api/invoices/{dto!.Id}", InvoiceForm(null, "NF-NEW", "K2", cancelled: true));
        update.EnsureSuccessStatusCode();
        var updated = await update.Content.ReadFromJsonAsync<OrderInvoiceDto>(JsonOptions);
        updated!.InvoiceNumber.Should().Be("NF-NEW");
        updated.IsCancelled.Should().BeTrue();

        var del = await Client.DeleteAsync($"/api/invoices/{dto.Id}");
        del.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var getAfter = await Client.GetAsync($"/api/invoices/{dto.Id}");
        getAfter.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetOrderInvoice_OwnerCanRead_OtherCustomerForbidden()
    {
        var (customerId, orderId) = await SeedOrderAsync();
        AsAdmin();
        (await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-OWN", "K"))).EnsureSuccessStatusCode();

        AsCustomer(customerId);
        var owner = await Client.GetFromJsonAsync<OrderInvoiceDto>($"/api/orders/{orderId}/invoice", JsonOptions);
        owner!.OrderId.Should().Be(orderId);

        AsCustomer(Guid.NewGuid());
        var stranger = await Client.GetAsync($"/api/orders/{orderId}/invoice");
        stranger.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OrderStatus_AwaitingInvoice_Then_InvoiceIssued_RecordsTimeline()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }))).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.AwaitingInvoice }))).EnsureSuccessStatusCode();
        // Emitir NF exige uma nota fiscal válida associada (regra de negócio).
        (await Client.PostAsync("/api/invoices", InvoiceForm(orderId, "NF-TL", "K-TL"))).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.InvoiceIssued }))).EnsureSuccessStatusCode();

        var tracking = await Client.GetFromJsonAsync<OrderTrackingDto>($"/api/orders/{orderId}/tracking", JsonOptions);
        tracking!.Status.Should().Be(OrderStatus.InvoiceIssued);
        tracking.History.Should().Contain(h => h.NewStatus == OrderStatus.AwaitingInvoice);
        tracking.History.Should().Contain(h => h.NewStatus == OrderStatus.InvoiceIssued);
    }

    [Fact]
    public async Task ChangeStatus_ToInvoiceIssued_WithoutInvoice_Returns409()
    {
        var (customerId, orderId) = await SeedOrderAsync();

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }))).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.AwaitingInvoice }))).EnsureSuccessStatusCode();

        // Sem nenhuma nota fiscal associada, emitir deve ser bloqueado.
        var issued = await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.InvoiceIssued }));
        issued.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var tracking = await Client.GetFromJsonAsync<OrderTrackingDto>($"/api/orders/{orderId}/tracking", JsonOptions);
        tracking!.Status.Should().Be(OrderStatus.AwaitingInvoice);
    }
}
