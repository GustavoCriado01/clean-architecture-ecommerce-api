using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Abstractions.Services;
using Store.Application.Carts.Dtos;
using Store.Application.Carts.Queries;
using Store.Application.Common;
using Store.Application.Orders.Commands;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;
using Store.Application.Invoices.Dtos;
using Store.Application.Invoices.Queries;
using Store.Domain.Orders;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class OrdersController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public OrdersController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpPost]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateOrderRequest request,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] ICommandHandler<CreateOrderFromCartCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin"))
        {
            var cart = await cartQuery.HandleAsync(new GetCartQuery(request.CartId), cancellationToken);
            if (_currentUser.UserId != cart.CustomerId) return Forbid();
        }

        var command = new CreateOrderFromCartCommand(request.CartId, request.ShippingAddressId, request.CouponCode);
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpGet]
    [RequirePermission(Permission.ViewOrders)]
    public async Task<ActionResult<PagedResponse<OrderSummaryDto>>> Search(
        [FromQuery] OrderStatus? status,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] Guid? customerId,
        [FromQuery] string? orderNumber,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchOrdersQuery, PagedResult<OrderSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchOrdersQuery(
            status,
            dateFrom,
            dateTo,
            customerId,
            orderNumber,
            page > 0 ? page : 1,
            pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    /// <summary>
    /// Autocomplete de pedidos por número, nome ou e-mail do cliente — usado em
    /// telas administrativas (ex.: associar nota fiscal) para o admin não precisar
    /// do GUID interno do pedido.
    /// </summary>
    [HttpGet("lookup")]
    [RequirePermission(Permission.ViewOrders)]
    public async Task<ActionResult<IReadOnlyList<OrderLookupDto>>> Lookup(
        [FromQuery] string? term,
        [FromQuery] int limit,
        [FromServices] IQueryHandler<SearchOrdersForLookupQuery, IReadOnlyList<OrderLookupDto>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SearchOrdersForLookupQuery(term, limit > 0 ? limit : 10), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOrderByIdQuery(id), cancellationToken);
        if (!IsOrderOwnerOrAdmin(dto.CustomerId)) return Forbid();
        return Ok(dto);
    }

    [HttpPatch("{id:guid}/status")]
    [RequirePermission(Permission.ManageOrderFulfillment)]
    public async Task<IActionResult> ChangeStatus(
        Guid id,
        [FromBody] ChangeOrderStatusRequest request,
        [FromServices] ICommandHandler<ChangeOrderStatusCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ChangeOrderStatusCommand(id, request.NewStatus), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromBody] CancelOrderRequest? request,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> orderQuery,
        [FromServices] ICommandHandler<CancelOrderCommand> handler,
        CancellationToken cancellationToken)
    {
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin)
        {
            var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(id), cancellationToken);
            if (_currentUser.UserId != order.CustomerId) return Forbid();
        }
        // ADR-044 — cancelamento administrativo exige motivo + confirmação (número do
        // pedido). A flag IsAdministrative carrega o papel real para o handler validar.
        await handler.HandleAsync(
            new CancelOrderCommand(id, request?.Reason, request?.ConfirmationText, isAdmin),
            cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/refund")]
    [RequirePermission(Permission.ManagePayments)]
    public async Task<IActionResult> Refund(
        Guid id,
        [FromBody] RefundOrderRequest request,
        [FromServices] ICommandHandler<RefundOrderCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new RefundOrderCommand(id, request.RestockItems, request.Reason, request.ConfirmationText),
            cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/tracking-code")]
    [RequirePermission(Permission.ManageOrderFulfillment)]
    public async Task<IActionResult> SetTrackingCode(
        Guid id,
        [FromBody] SetTrackingCodeRequest request,
        [FromServices] ICommandHandler<SetOrderTrackingCodeCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new SetOrderTrackingCodeCommand(id, request.TrackingCode),
            cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/tracking")]
    public async Task<ActionResult<OrderTrackingDto>> GetTracking(
        Guid id,
        [FromServices] IQueryHandler<GetOrderTrackingQuery, OrderTrackingDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOrderTrackingQuery(id), cancellationToken);
        if (!IsOrderOwnerOrAdmin(dto.CustomerId)) return Forbid();
        return Ok(dto);
    }

    [HttpGet("by-number/{orderNumber}/tracking")]
    [RequirePermission(Permission.ViewOrders)]
    public async Task<ActionResult<OrderTrackingDto>> GetTrackingByNumber(
        string orderNumber,
        [FromServices] IQueryHandler<GetOrderTrackingByNumberQuery, OrderTrackingDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOrderTrackingByNumberQuery(orderNumber), cancellationToken);
        return Ok(dto);
    }

    [HttpGet("{id:guid}/invoice")]
    public async Task<ActionResult<OrderInvoiceDto>> GetInvoice(
        Guid id,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> orderQuery,
        [FromServices] IQueryHandler<GetInvoiceByOrderIdQuery, OrderInvoiceDto?> handler,
        CancellationToken cancellationToken)
    {
        // Verifica posse do pedido antes de revelar a nota — cliente só acessa a
        // própria. Admin acessa qualquer uma.
        var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(id), cancellationToken);
        if (!IsOrderOwnerOrAdmin(order.CustomerId)) return Forbid();

        var invoice = await handler.HandleAsync(new GetInvoiceByOrderIdQuery(id), cancellationToken);
        if (invoice is null) return NotFound();
        return Ok(invoice);
    }

    private bool IsOrderOwnerOrAdmin(Guid orderCustomerId) =>
        User.IsInRole("Admin") || _currentUser.UserId == orderCustomerId;
}

public sealed record CreateOrderRequest(Guid CartId, Guid ShippingAddressId, string? CouponCode);
public sealed record ChangeOrderStatusRequest(Store.Domain.Orders.OrderStatus NewStatus);
public sealed record CancelOrderRequest(string? Reason, string? ConfirmationText = null);
public sealed record RefundOrderRequest(bool RestockItems, string? Reason, string? ConfirmationText = null);
public sealed record SetTrackingCodeRequest(string TrackingCode);
