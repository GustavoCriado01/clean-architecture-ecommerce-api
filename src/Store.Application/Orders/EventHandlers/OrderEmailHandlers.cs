using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Notifications;
using Store.Domain.Invoices;
using Store.Domain.Orders;

namespace Store.Application.Orders.EventHandlers;

/// <summary>
/// Carrega <see cref="Order"/> + <see cref="Store.Domain.Customers.Customer"/>
/// e produz o dicionário de placeholders base usado por todos os e-mails de
/// pedido. Centralizado para evitar duplicação.
/// </summary>
internal static class OrderEmailModel
{
    public static async Task<(string CustomerEmail, IDictionary<string, string> Model)?> BuildAsync(
        Guid orderId,
        IOrderRepository orders,
        ICustomerRepository customers,
        CancellationToken cancellationToken,
        IDictionary<string, string>? extras = null)
    {
        var order = await orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return null;

        // ADR-037 — e-mail usa o SNAPSHOT do cliente/endereço/itens do pedido, não o
        // estado atual do cadastro (que pode ter mudado). O envio vai para o e-mail do
        // snapshot (destino histórico da compra). `customers` é mantido na assinatura
        // por compatibilidade dos callers, mas não é mais consultado aqui.
        _ = customers;
        var snapshot = order.CustomerSnapshot;

        var itemCount = order.Items.Sum(i => i.Quantity);
        var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["orderNumber"] = order.OrderNumber,
            ["customerName"] = snapshot.Name,
            ["customerEmail"] = snapshot.Email,
            ["date"] = order.CreatedAt.ToString("dd/MM/yyyy"),
            ["itemCount"] = itemCount.ToString(),
            ["subtotal"] = order.Subtotal.Amount.ToString("F2"),
            ["shipping"] = order.ShippingCost.Amount.ToString("F2"),
            ["discount"] = order.Discount.Amount.ToString("F2"),
            ["total"] = order.Total.Amount.ToString("F2"),
            ["trackingCode"] = order.TrackingCode ?? "O código de rastreio ainda não foi informado.",
            // Blocos HTML/text (injetados raw via chaves *Html) — detalhe do pedido.
            ["itemsHtml"] = OrderEmailHtml.ItemsTableHtml(order.Items),
            ["itemsText"] = OrderEmailHtml.ItemsText(order.Items),
            ["addressHtml"] = OrderEmailHtml.AddressHtml(order.ShippingAddress),
            ["addressText"] = OrderEmailHtml.AddressText(order.ShippingAddress),
        };
        if (extras is not null)
            foreach (var kv in extras) model[kv.Key] = kv.Value;

        return (snapshot.Email, model);
    }
}

internal abstract class OrderEmailHandlerBase
{
    protected readonly IEmailDispatcher Email;
    protected readonly IOrderRepository Orders;
    protected readonly ICustomerRepository Customers;
    protected readonly ILogger Logger;
    protected readonly string? AdminAddress;

    protected OrderEmailHandlerBase(
        IEmailDispatcher email,
        IOrderRepository orders,
        ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options,
        ILogger logger)
    {
        Email = email;
        Orders = orders;
        Customers = customers;
        Logger = logger;
        AdminAddress = options.Value.AdminAddress;
    }

    /// <summary>
    /// Wrapper que isola falhas de enfileiramento (Hangfire/DB indisponível,
    /// template ausente etc.) para não cancelar a transação principal do
    /// pedido. O envio real é assíncrono — aqui só criamos o EmailLog Pending
    /// e enfileiramos o job.
    /// </summary>
    protected async Task SafeSendAsync(
        string templateKey,
        string to,
        IDictionary<string, string> model,
        Guid orderId,
        CancellationToken ct)
    {
        try
        {
            // Dedup (ADR-039): no máximo um e-mail por (template, pedido) — evita
            // duplicar confirmação/status do mesmo pedido em reprocessamentos.
            await Email.EnqueueAsync(
                templateKey, to, model, correlationId: orderId.ToString(), ct,
                dedupeKey: $"{templateKey}:{orderId}");
        }
        catch (Exception ex)
        {
            Logger.LogError(
                ex,
                "Falha ao enfileirar e-mail '{TemplateKey}' para {To} (pedido {OrderId}).",
                templateKey, to, orderId);
        }
    }
}

internal sealed class OrderCreatedEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderCreatedDomainEvent>
{
    public OrderCreatedEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderCreatedEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderCreatedDomainEvent e, CancellationToken ct)
    {
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct);
        if (built is null) return;
        await SafeSendAsync("customer.order.created", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
        if (!string.IsNullOrWhiteSpace(AdminAddress))
            await SafeSendAsync("admin.sale.created", AdminAddress, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderPaidEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderPaidDomainEvent>
{
    public OrderPaidEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderPaidEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderPaidDomainEvent e, CancellationToken ct)
    {
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct);
        if (built is null) return;
        await SafeSendAsync("customer.order.payment_confirmed", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderPreparingEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderPreparingDomainEvent>
{
    public OrderPreparingEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderPreparingEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderPreparingDomainEvent e, CancellationToken ct)
    {
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct);
        if (built is null) return;
        await SafeSendAsync("customer.order.preparing", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderInvoicePendingEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderInvoicePendingDomainEvent>
{
    public OrderInvoicePendingEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderInvoicePendingEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderInvoicePendingDomainEvent e, CancellationToken ct)
    {
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct);
        if (built is null) return;
        await SafeSendAsync("customer.order.invoice_pending", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderInvoiceIssuedEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderInvoiceIssuedDomainEvent>
{
    private readonly IOrderInvoiceRepository _invoices;

    public OrderInvoiceIssuedEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOrderInvoiceRepository invoices,
        IOptions<EmailNotificationOptions> options, ILogger<OrderInvoiceIssuedEmailHandler> logger)
        : base(email, orders, customers, options, logger)
    {
        _invoices = invoices;
    }

    public async Task HandleAsync(OrderInvoiceIssuedDomainEvent e, CancellationToken ct)
    {
        var invoice = await _invoices.GetByOrderIdAsync(e.OrderId, ct);
        var extras = new Dictionary<string, string>
        {
            ["invoiceNumber"] = invoice?.InvoiceNumber ?? "—",
            ["invoiceKey"] = invoice?.InvoiceKey ?? "—",
        };
        if (!string.IsNullOrWhiteSpace(invoice?.InvoiceFileUrl))
            extras["invoiceDownloadUrl"] = invoice!.InvoiceFileUrl!;

        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct, extras);
        if (built is null) return;
        await SafeSendAsync("customer.order.invoice_issued", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderInvoiceCancelledEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderInvoiceCancelledDomainEvent>
{
    public OrderInvoiceCancelledEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderInvoiceCancelledEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderInvoiceCancelledDomainEvent e, CancellationToken ct)
    {
        var extras = new Dictionary<string, string> { ["invoiceNumber"] = e.InvoiceNumber };
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct, extras);
        if (built is null) return;
        await SafeSendAsync("customer.order.invoice_cancelled", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderShippedEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderShippedDomainEvent>
{
    public OrderShippedEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderShippedEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderShippedDomainEvent e, CancellationToken ct)
    {
        var extras = new Dictionary<string, string>
        {
            ["trackingCode"] = string.IsNullOrWhiteSpace(e.TrackingCode)
                ? "O código de rastreio ainda não foi informado."
                : e.TrackingCode!,
        };
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct, extras);
        if (built is null) return;
        await SafeSendAsync("customer.order.shipped", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

internal sealed class OrderDeliveredEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderDeliveredDomainEvent>
{
    public OrderDeliveredEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderDeliveredEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderDeliveredDomainEvent e, CancellationToken ct)
    {
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct);
        if (built is null) return;
        await SafeSendAsync("customer.order.delivered", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
    }
}

// EMAIL/RESEND SPRINT — o domínio não emite OrderRefundedDomainEvent; o estorno
// é consolidado em OrderCanceledDomainEvent (ver OrderCancellationService). Por
// isso o handler abaixo cobre cancelamento *e* reembolso, enviando os templates
// de cancelamento para cliente e admin. Templates dedicados de reembolso
// (customer.order.refunded / admin.order.refunded) ficam disponíveis no seed
// para uso manual/futuro.
internal sealed class OrderCanceledEmailHandler
    : OrderEmailHandlerBase, IDomainEventHandler<OrderCanceledDomainEvent>
{
    public OrderCanceledEmailHandler(
        IEmailDispatcher email, IOrderRepository orders, ICustomerRepository customers,
        IOptions<EmailNotificationOptions> options, ILogger<OrderCanceledEmailHandler> logger)
        : base(email, orders, customers, options, logger) { }

    public async Task HandleAsync(OrderCanceledDomainEvent e, CancellationToken ct)
    {
        var extras = new Dictionary<string, string>
        {
            ["reason"] = string.IsNullOrWhiteSpace(e.Reason) ? "Não informado." : e.Reason!,
        };
        var built = await OrderEmailModel.BuildAsync(e.OrderId, Orders, Customers, ct, extras);
        if (built is null) return;
        await SafeSendAsync("customer.order.cancelled", built.Value.CustomerEmail, built.Value.Model, e.OrderId, ct);
        if (!string.IsNullOrWhiteSpace(AdminAddress))
            await SafeSendAsync("admin.order.cancelled", AdminAddress, built.Value.Model, e.OrderId, ct);
    }
}
