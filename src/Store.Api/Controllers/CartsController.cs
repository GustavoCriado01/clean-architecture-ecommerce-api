using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Carts.Commands;
using Store.Application.Carts.Dtos;
using Store.Application.Carts.Queries;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/carts")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class CartsController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public CartsController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpPost]
    public async Task<ActionResult<object>> Create(
        [FromServices] ICommandHandler<CreateCartCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var id = await handler.HandleAsync(new CreateCartCommand(_currentUser.UserId.Value), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpPost("sync")]
    public async Task<ActionResult<CartDto>> Sync(
        [FromBody] CartItemsRequest request,
        [FromServices] ICommandHandler<SyncCartCommand, CartDto> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var dto = await handler.HandleAsync(
            new SyncCartCommand(_currentUser.UserId.Value, request.Items ?? Array.Empty<CartItemInput>()),
            cancellationToken);
        return Ok(dto);
    }

    [HttpPut("items")]
    public async Task<ActionResult<CartDto>> ReplaceItems(
        [FromBody] CartItemsRequest request,
        [FromServices] ICommandHandler<ReplaceCartItemsCommand, CartDto> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var dto = await handler.HandleAsync(
            new ReplaceCartItemsCommand(_currentUser.UserId.Value, request.Items ?? Array.Empty<CartItemInput>()),
            cancellationToken);
        return Ok(dto);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CartDto>> Get(
        Guid id,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetCartQuery(id), cancellationToken);
        if (!IsCartOwnerOrAdmin(dto.CustomerId)) return Forbid();
        return Ok(dto);
    }

    [HttpPost("{id:guid}/items")]
    public async Task<IActionResult> AddItem(
        Guid id,
        [FromBody] AddCartItemRequest request,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] ICommandHandler<AddItemToCartCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        await handler.HandleAsync(new AddItemToCartCommand(id, request.ProductId, request.Quantity), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/items/{productId:guid}")]
    public async Task<IActionResult> UpdateItemQuantity(
        Guid id,
        Guid productId,
        [FromBody] UpdateCartItemRequest request,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] ICommandHandler<UpdateCartItemQuantityCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        await handler.HandleAsync(new UpdateCartItemQuantityCommand(id, productId, request.Quantity), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/items/{productId:guid}")]
    public async Task<IActionResult> RemoveItem(
        Guid id,
        Guid productId,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] ICommandHandler<RemoveCartItemCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        await handler.HandleAsync(new RemoveCartItemCommand(id, productId), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/items")]
    public async Task<IActionResult> Clear(
        Guid id,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] ICommandHandler<ClearCartCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        await handler.HandleAsync(new ClearCartCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/coupon/preview")]
    public async Task<ActionResult<ApplyCouponPreviewDto>> CouponPreview(
        Guid id,
        [FromBody] ApplyCouponRequest request,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] IQueryHandler<ApplyCouponPreviewQuery, ApplyCouponPreviewDto> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        var dto = await handler.HandleAsync(new ApplyCouponPreviewQuery(id, request.CouponCode), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/shipping/calculate")]
    public async Task<ActionResult<ShippingQuoteDto>> CalculateShipping(
        Guid id,
        [FromBody] CalculateShippingRequest request,
        [FromServices] IQueryHandler<GetCartQuery, CartDto> cartQuery,
        [FromServices] IQueryHandler<CalculateShippingQuery, ShippingQuoteDto> handler,
        CancellationToken cancellationToken)
    {
        if (!await EnsureCartOwnerOrAdmin(id, cartQuery, cancellationToken)) return Forbid();
        var dto = await handler.HandleAsync(new CalculateShippingQuery(id, request.ShippingAddressId), cancellationToken);
        return Ok(dto);
    }

    private bool IsCartOwnerOrAdmin(Guid cartCustomerId) =>
        User.IsInRole("Admin") || _currentUser.UserId == cartCustomerId;

    private async Task<bool> EnsureCartOwnerOrAdmin(
        Guid cartId,
        IQueryHandler<GetCartQuery, CartDto> cartQuery,
        CancellationToken cancellationToken)
    {
        if (User.IsInRole("Admin")) return true;
        var cart = await cartQuery.HandleAsync(new GetCartQuery(cartId), cancellationToken);
        return _currentUser.UserId == cart.CustomerId;
    }
}

public sealed record CartItemsRequest(IReadOnlyList<CartItemInput>? Items);
public sealed record AddCartItemRequest(Guid ProductId, int Quantity);
public sealed record UpdateCartItemRequest(int Quantity);
public sealed record ApplyCouponRequest(string CouponCode);
public sealed record CalculateShippingRequest(Guid ShippingAddressId);
