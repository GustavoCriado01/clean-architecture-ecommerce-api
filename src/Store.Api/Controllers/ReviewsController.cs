using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Reviews;
using Store.Application.Reviews.Commands;
using Store.Application.Reviews.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Avaliações de produto (ADR-053). Leitura pública; criar/reagir exige cliente
/// logado. Moderação fica no <c>AdminReviewsController</c>.
/// </summary>
[ApiController]
[Route("api")]
public sealed class ReviewsController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public ReviewsController(ICurrentUserService currentUser) => _currentUser = currentUser;

    [HttpGet("products/{productId:guid}/reviews")]
    [AllowAnonymous]
    public async Task<ActionResult<ProductReviewsDto>> List(
        Guid productId,
        [FromServices] IQueryHandler<GetProductReviewsQuery, ProductReviewsDto> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        // Quando há token de cliente, marca "amei"/"minha"; anônimo continua funcionando.
        var customerId = _currentUser.UserId;
        var dto = await handler.HandleAsync(
            new GetProductReviewsQuery(productId, customerId, page, pageSize), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("products/{productId:guid}/reviews")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<ReviewDto>> Create(
        Guid productId,
        [FromBody] CreateReviewBody body,
        [FromServices] ICommandHandler<CreateReviewCommand, ReviewDto> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var command = new CreateReviewCommand(productId, _currentUser.UserId.Value, body.Rating, body.Comment);
        return Ok(await handler.HandleAsync(command, cancellationToken));
    }

    [HttpPost("reviews/{reviewId:guid}/love")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<ToggleLoveResultDto>> ToggleLove(
        Guid reviewId,
        [FromServices] ICommandHandler<ToggleReviewLoveCommand, ToggleLoveResultDto> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();
        var result = await handler.HandleAsync(
            new ToggleReviewLoveCommand(reviewId, _currentUser.UserId.Value), cancellationToken);
        return Ok(result);
    }
}

/// <summary>Corpo do POST de avaliação (o produto vem da rota; o cliente, do token).</summary>
public sealed record CreateReviewBody(int Rating, string Comment);
