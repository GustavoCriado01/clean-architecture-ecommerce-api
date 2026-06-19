using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Products.Dtos;
using Store.Application.Wishlist.Commands;
using Store.Application.Wishlist.Dtos;
using Store.Application.Wishlist.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/wishlist")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class WishlistController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public WishlistController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<ProductSummaryDto>>> List(
        [FromServices] IQueryHandler<ListWishlistQuery, PagedResult<ProductSummaryDto>> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.UserId is null) return Forbid();
        var result = await handler.HandleAsync(
            new ListWishlistQuery(_currentUser.UserId.Value, page, pageSize), cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("ids")]
    public async Task<ActionResult<IReadOnlyList<Guid>>> ListIds(
        [FromServices] IQueryHandler<ListWishlistIdsQuery, IReadOnlyList<Guid>> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var ids = await handler.HandleAsync(new ListWishlistIdsQuery(_currentUser.UserId.Value), cancellationToken);
        return Ok(ids);
    }

    [HttpPost("merge")]
    public async Task<ActionResult<IReadOnlyList<Guid>>> Merge(
        [FromBody] MergeWishlistRequest request,
        [FromServices] ICommandHandler<MergeWishlistCommand, IReadOnlyList<Guid>> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var ids = await handler.HandleAsync(
            new MergeWishlistCommand(_currentUser.UserId.Value, request.ProductIds ?? Array.Empty<Guid>()),
            cancellationToken);
        return Ok(ids);
    }

    [HttpPost("{productId:guid}")]
    public async Task<ActionResult<WishlistToggleResultDto>> Toggle(
        Guid productId,
        [FromServices] ICommandHandler<ToggleWishlistItemCommand, WishlistToggleResultDto> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var result = await handler.HandleAsync(
            new ToggleWishlistItemCommand(_currentUser.UserId.Value, productId), cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{productId:guid}")]
    public async Task<IActionResult> Remove(
        Guid productId,
        [FromServices] ICommandHandler<RemoveWishlistItemCommand> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        await handler.HandleAsync(
            new RemoveWishlistItemCommand(_currentUser.UserId.Value, productId), cancellationToken);
        return NoContent();
    }
}

public sealed record MergeWishlistRequest(IReadOnlyList<Guid>? ProductIds);
