using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Carts.Dtos;
using Store.Application.Carts.Queries;
using Store.Application.Orders.Commands;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;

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
    [Authorize(Policy = "AdminOnly")]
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
        if (!User.IsInRole("Admin"))
        {
            var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(id), cancellationToken);
            if (_currentUser.UserId != order.CustomerId) return Forbid();
        }
        await handler.HandleAsync(new CancelOrderCommand(id, request?.Reason), cancellationToken);
        return NoContent();
    }

    private bool IsOrderOwnerOrAdmin(Guid orderCustomerId) =>
        User.IsInRole("Admin") || _currentUser.UserId == orderCustomerId;
}

public sealed record CreateOrderRequest(Guid CartId, Guid ShippingAddressId, string? CouponCode);
public sealed record ChangeOrderStatusRequest(Store.Domain.Orders.OrderStatus NewStatus);
public sealed record CancelOrderRequest(string? Reason);
