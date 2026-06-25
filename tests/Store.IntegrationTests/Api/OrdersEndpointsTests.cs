using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Store.Api.Common;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.IntegrationTests.Api;

[Collection(IntegrationCollection.Name)]
public sealed class OrdersEndpointsTests : IntegrationTestBase
{
    public OrdersEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    private async Task<(Guid customerId, Guid cartId, Guid addressId, Guid productId)> SeedReadyCartAsync(
        decimal unitPrice = 100m,
        int stock = 5,
        int quantity = 2)
    {
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId, price: unitPrice, stock: stock);
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity);
        return (customerId, cartId, addressId, productId);
    }

    [Fact]
    public async Task PostOrder_FromValidCart_Creates()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = await ReadIdAsync(response);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.CustomerId.Should().Be(customerId);
        dto.Items.Should().NotBeEmpty();
        dto.Status.Should().Be(OrderStatus.Created);
        dto.Total.Amount.Should().BeGreaterThan(0m);
    }

    [Fact]
    public async Task PostOrder_CartFromAnotherCustomer_Returns403()
    {
        var (_, cartId, addressId, _) = await SeedReadyCartAsync();

        AsCustomer(Guid.NewGuid());
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostOrder_UnknownAddress_Returns404()
    {
        var (customerId, cartId, _, _) = await SeedReadyCartAsync();

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = Guid.NewGuid(),
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostOrder_EmptyCart_Returns400()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var cartId = await CreateCartAsCustomerAsync(customerId);

        AsCustomer(customerId);
        var response = await Client.PostAsJsonAsync("/api/orders", new
        {
            CartId = cartId,
            ShippingAddressId = addressId,
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetOrder_OwnerOrAdmin_Returns200_OtherCustomer_Returns403()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var owner = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        owner!.Id.Should().Be(orderId);

        AsAdmin();
        var admin = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        admin!.Id.Should().Be(orderId);

        AsCustomer(Guid.NewGuid());
        var stranger = await Client.GetAsync($"/api/orders/{orderId}");
        stranger.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PatchStatus_AdminOnly_TransitionsToAwaitingPayment()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/status",
            new { NewStatus = (int)OrderStatus.AwaitingPayment });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public async Task PatchStatus_CustomerToken_Returns403()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/status",
            new { NewStatus = (int)OrderStatus.AwaitingPayment });
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PatchCancel_OwnerCanCancel_PersistsCanceledStatus()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/cancel",
            new { Reason = "mudei de ideia" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.Status.Should().Be(OrderStatus.Canceled);
    }

    [Fact]
    public async Task ListCustomerOrders_OwnerSeesOwnOrder()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var list = await Client.GetFromJsonAsync<PagedResponse<OrderSummaryDto>>(
            $"/api/customers/{customerId}/orders?page=1&pageSize=50", JsonOptions);
        list!.Data.Should().Contain(o => o.Id == orderId);
    }

    // ---- Autocomplete de pedidos (#2): por número, nome e e-mail -----------

    [Fact]
    public async Task Lookup_ByOrderNumber_And_CustomerName_ReturnsOrderWithFriendlyIdentifiers()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        var number = order!.OrderNumber;

        // Por número do pedido (contains).
        var byNumber = await Client.GetFromJsonAsync<List<OrderLookupDto>>(
            $"/api/orders/lookup?term={number[..8]}", JsonOptions);
        byNumber!.Should().Contain(o => o.Id == orderId && o.OrderNumber == number);
        byNumber!.Single(o => o.Id == orderId).CustomerName.Should().NotBeNullOrWhiteSpace();
        byNumber!.Single(o => o.Id == orderId).CustomerEmail.Should().Contain("@");

        // Por nome do cliente (contains) — RegisterCustomerAsync usa "Cliente Teste".
        var byName = await Client.GetFromJsonAsync<List<OrderLookupDto>>(
            "/api/orders/lookup?term=Cliente", JsonOptions);
        byName!.Should().Contain(o => o.Id == orderId);

        // Termo improvável => não retorna o pedido.
        var none = await Client.GetFromJsonAsync<List<OrderLookupDto>>(
            "/api/orders/lookup?term=zzz-nao-existe-zzz", JsonOptions);
        none!.Should().NotContain(o => o.Id == orderId);
    }

    [Fact]
    public async Task Lookup_AsCustomer_Forbidden()
    {
        var (customerId, _, _, _) = await SeedReadyCartAsync();

        AsCustomer(customerId);
        var resp = await Client.GetAsync("/api/orders/lookup?term=ORD");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---- Phase 12: bloqueio Preparing/Shipped + orderNumber filter ---------

    [Fact]
    public async Task PatchStatus_ToPreparing_WithoutApprovedPayment_Returns409()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        // Cria payment Pending mas NÃO aprova.
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();

        AsAdmin();
        var response = await Client.PatchAsync(
            $"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PatchStatus_ToPaid_WithoutApprovedPayment_Returns409()
    {
        // Phase 14 fix: admin could flip an order to Paid while payment was Pending.
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();

        AsAdmin();
        var response = await Client.PatchAsync(
            $"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Paid }));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PatchStatus_ToPreparing_WithApprovedPayment_Returns204()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var response = await Client.PatchAsync(
            $"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task SearchOrders_ByOrderNumber_MatchesPartial()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var orderDto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        var partial = orderDto!.OrderNumber[..10];

        var list = await Client.GetFromJsonAsync<PagedResponse<OrderSummaryDto>>(
            $"/api/orders?orderNumber={partial}", JsonOptions);

        list!.Data.Should().NotBeEmpty();
        list.Data.Should().Contain(o => o.Id == orderId);
    }

    // ---- Phase 13: POST /orders/{id}/refund -----------------------------

    [Fact]
    public async Task PostRefund_PaidOrder_Restock_Returns204_AndIncreasesStock()
    {
        // quantity = 2 (default do seed). Restock deve devolver 2 ao estoque.
        var (customerId, cartId, addressId, productId) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var stockBefore = (await Client.GetFromJsonAsync<Store.Application.Products.Dtos.ProductDto>(
            $"/api/products/{productId}", JsonOptions))!.Stock;

        // ADR-044 — estorno exige motivo + confirmação (número do pedido).
        var orderNumber = (await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions))!.OrderNumber;
        var refund = await Client.PostAsJsonAsync(
            $"/api/orders/{orderId}/refund",
            new { RestockItems = true, Reason = "cliente desistiu", ConfirmationText = orderNumber });
        refund.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        // BUGFIX SPRINT — refund agora deixa o pedido em Canceled
        // (Refunded é exclusivo do Payment).
        order!.Status.Should().Be(OrderStatus.Canceled);

        var stockAfter = (await Client.GetFromJsonAsync<Store.Application.Products.Dtos.ProductDto>(
            $"/api/products/{productId}", JsonOptions))!.Stock;
        stockAfter.Should().Be(stockBefore + 2);
    }

    [Fact]
    public async Task PostRefund_PaidOrderBeforeShipping_RestocksAutomatically()
    {
        // RESERVA DE ESTOQUE: reembolso antes do envio devolve o estoque físico
        // automaticamente (reservas Consumed reabastecidas) — o flag RestockItems
        // é legado e ignorado.
        var (customerId, cartId, addressId, productId) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var stockBefore = (await Client.GetFromJsonAsync<Store.Application.Products.Dtos.ProductDto>(
            $"/api/products/{productId}", JsonOptions))!.Stock;

        var orderNumber = (await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions))!.OrderNumber;
        var refund = await Client.PostAsJsonAsync(
            $"/api/orders/{orderId}/refund",
            new { RestockItems = false, Reason = "produto defeituoso", ConfirmationText = orderNumber });
        refund.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var stockAfter = (await Client.GetFromJsonAsync<Store.Application.Products.Dtos.ProductDto>(
            $"/api/products/{productId}", JsonOptions))!.Stock;
        stockAfter.Should().Be(stockBefore + 2);
    }

    [Fact]
    public async Task PostRefund_ShippedOrder_Returns409()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }))).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Shipped }))).EnsureSuccessStatusCode();

        // Passa motivo + confirmação válidos para chegar ao bloqueio por status (409),
        // não parar na validação de motivo (400).
        var orderNumber = (await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions))!.OrderNumber;
        var refund = await Client.PostAsJsonAsync(
            $"/api/orders/{orderId}/refund",
            new { RestockItems = false, Reason = "tentativa", ConfirmationText = orderNumber });
        refund.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ADR-044 — estorno sem confirmação (número do pedido) é bloqueado (409).
    [Fact]
    public async Task PostRefund_WithoutConfirmation_Returns409()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        var refund = await Client.PostAsJsonAsync(
            $"/api/orders/{orderId}/refund",
            new { RestockItems = true, Reason = "motivo", ConfirmationText = "NUMERO-ERRADO" });
        refund.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refund.Content.ReadAsStringAsync()).Should().Contain("confirmation_required");
    }

    // ---- Phase 13: tracking endpoints -----------------------------------

    [Fact]
    public async Task GetTracking_OwnerSeesHistory()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var response = await Client.GetAsync($"/api/orders/{orderId}/tracking");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetTracking_HistoryEntries_IncludeChangedByUserName()
    {
        // Phase 14: tracking response now resolves ChangedByUserName from the
        // Customers table (batch lookup, no N+1). After simulate-approval the
        // history has at least one Customer-actor and one Admin-actor entry.
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        AsCustomer(customerId);
        var response = await Client.GetAsync($"/api/orders/{orderId}/tracking");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var history = body.GetProperty("history").EnumerateArray().ToList();
        history.Should().NotBeEmpty();

        // The new field is always present in the contract (null or non-null).
        foreach (var h in history)
        {
            h.TryGetProperty("changedByUserName", out _).Should().BeTrue();
        }

        // The entry triggered by the customer (CreatePayment → Created → AwaitingPayment)
        // must resolve to the seeded customer's name. The integration `AsAdmin()`
        // uses a synthetic Guid so the admin actor may not exist in Customers —
        // we don't assert on that side, but we do verify the lookup actually
        // works when the actor IS in the table.
        var customerEntries = history
            .Where(h => h.TryGetProperty("changedByRole", out var r)
                && r.ValueKind == JsonValueKind.String
                && r.GetString() == "Customer")
            .ToList();
        customerEntries.Should().NotBeEmpty();
        customerEntries.Should().AllSatisfy(h =>
            h.GetProperty("changedByUserName").GetString().Should().NotBeNullOrEmpty());
    }

    [Fact]
    public async Task GetTracking_StrangerCustomer_Returns403()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(Guid.NewGuid());
        var response = await Client.GetAsync($"/api/orders/{orderId}/tracking");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PatchTrackingCode_AdminOnly_AfterPreparing_Persists()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        (await Client.PatchAsync($"/api/orders/{orderId}/status",
            JsonContent.Create(new { NewStatus = OrderStatus.Preparing }))).EnsureSuccessStatusCode();

        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/tracking-code",
            new { TrackingCode = "BR1234ABC" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task PatchTrackingCode_BeforePreparing_Returns400()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsAdmin();
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/tracking-code",
            new { TrackingCode = "BR1234ABC" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ----- BUGFIX SPRINT: cancel automaticamente reembolsa pagamento aprovado -----

    [Fact]
    public async Task PatchCancel_PaidOrder_RefundsPaymentAutomatically()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        // Cancela como cliente — deve reembolsar o pagamento aprovado.
        AsCustomer(customerId);
        var cancel = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/cancel",
            new { Reason = "cliente desistiu" });
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        order!.Status.Should().Be(OrderStatus.Canceled);

        var paymentJson = await Client.GetFromJsonAsync<JsonElement>($"/api/payments/{paymentId}", JsonOptions);
        paymentJson.GetProperty("status").GetString().Should().Be("Refunded");
    }

    [Fact]
    public async Task PatchCancel_OrderWithPendingPayment_DoesNotRefund()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        // Não aprova — pagamento fica Pending.
        var cancel = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/cancel",
            new { Reason = (string?)null });
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        order!.Status.Should().Be(OrderStatus.Canceled);

        // Pagamento permanece Pending — não há refund para um pagamento não aprovado.
        AsAdmin();
        var paymentJson = await Client.GetFromJsonAsync<JsonElement>($"/api/payments/{paymentId}", JsonOptions);
        paymentJson.GetProperty("status").GetString().Should().Be("Pending");
    }

    [Fact]
    public async Task AdminChangeStatus_ToCanceled_PaidOrder_RefundsAutomatically()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();

        // Admin força Canceled via PATCH /status — também deve reembolsar.
        var response = await Client.PatchAsJsonAsync(
            $"/api/orders/{orderId}/status",
            new { NewStatus = OrderStatus.Canceled });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var order = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        order!.Status.Should().Be(OrderStatus.Canceled);

        var paymentJson = await Client.GetFromJsonAsync<JsonElement>($"/api/payments/{paymentId}", JsonOptions);
        paymentJson.GetProperty("status").GetString().Should().Be("Refunded");
    }

    // ---- ADR-048: janela de cancelamento do cliente + kill switches ---------

    [Fact]
    public async Task PatchCancel_AfterShipped_CustomerGets409_OrderAlreadyShipped()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();
        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        AsCustomer(customerId);
        var payResp = await Client.PostAsJsonAsync("/api/payments", new { OrderId = orderId, Method = "PIX" });
        payResp.EnsureSuccessStatusCode();
        var paymentId = await ReadIdAsync(payResp);

        AsAdmin();
        (await Client.PostAsync($"/api/payments/{paymentId}/simulate-approval", null)).EnsureSuccessStatusCode();
        (await Client.PatchAsJsonAsync($"/api/orders/{orderId}/status", new { NewStatus = OrderStatus.Preparing }))
            .EnsureSuccessStatusCode();
        (await Client.PatchAsJsonAsync($"/api/orders/{orderId}/status", new { NewStatus = OrderStatus.Shipped }))
            .EnsureSuccessStatusCode();

        // Cliente tenta cancelar pedido já enviado → bloqueado com mensagem clara.
        AsCustomer(customerId);
        var resp = await Client.PatchAsJsonAsync($"/api/orders/{orderId}/cancel", new { Reason = "mudei de ideia" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await resp.Content.ReadAsStringAsync();
        body.Should().Contain("order_already_shipped");
        body.Should().Contain("já foi enviado");

        var dto = await Client.GetFromJsonAsync<OrderDto>($"/api/orders/{orderId}", JsonOptions);
        dto!.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public async Task PostOrder_CheckoutDisabled_Returns409_ThenRestore()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();

        try
        {
            AsAdmin();
            (await Client.PutAsJsonAsync(
                $"/api/admin/feature-flags/{Store.Application.FeatureFlags.FeatureFlagKeys.Store.CheckoutEnabled}",
                new { isEnabled = false, reason = "manutenção (teste)" })).EnsureSuccessStatusCode();

            AsCustomer(customerId);
            var resp = await Client.PostAsJsonAsync("/api/orders", new { CartId = cartId, ShippingAddressId = addressId });
            resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await resp.Content.ReadAsStringAsync()).Should().Contain("feature_disabled");
        }
        finally
        {
            AsAdmin();
            await Client.PutAsJsonAsync(
                $"/api/admin/feature-flags/{Store.Application.FeatureFlags.FeatureFlagKeys.Store.CheckoutEnabled}",
                new { isEnabled = true, reason = "restore" });
        }
    }

    [Fact]
    public async Task PostOrder_MaintenanceMode_Returns409_ThenRestore()
    {
        var (customerId, cartId, addressId, _) = await SeedReadyCartAsync();

        try
        {
            AsAdmin();
            (await Client.PutAsJsonAsync(
                $"/api/admin/feature-flags/{Store.Application.FeatureFlags.FeatureFlagKeys.Store.MaintenanceModeEnabled}",
                new { isEnabled = true, reason = "manutenção (teste)" })).EnsureSuccessStatusCode();

            AsCustomer(customerId);
            var resp = await Client.PostAsJsonAsync("/api/orders", new { CartId = cartId, ShippingAddressId = addressId });
            resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await resp.Content.ReadAsStringAsync()).Should().Contain("feature_disabled");
        }
        finally
        {
            AsAdmin();
            await Client.PutAsJsonAsync(
                $"/api/admin/feature-flags/{Store.Application.FeatureFlags.FeatureFlagKeys.Store.MaintenanceModeEnabled}",
                new { isEnabled = false, reason = "restore" });
        }
    }
}
