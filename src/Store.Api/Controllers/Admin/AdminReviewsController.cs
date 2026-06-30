using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Reviews;
using Store.Application.Reviews.Commands;
using Store.Application.Reviews.Queries;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Moderação de avaliações (ADR-053): fila, ranking dos mais bem avaliados,
/// resposta da loja, reações (amei/resolvido) e exclusão.
/// </summary>
[ApiController]
[Route("api/admin/reviews")]
[RequirePermission(Permission.ViewReviews)]
public sealed class AdminReviewsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminReviewsPageDto>> List(
        [FromServices] IQueryHandler<GetRecentReviewsQuery, AdminReviewsPageDto> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await handler.HandleAsync(new GetRecentReviewsQuery(page, pageSize), cancellationToken));

    [HttpGet("top-rated")]
    public async Task<ActionResult<IReadOnlyList<TopRatedProductDto>>> TopRated(
        [FromServices] IQueryHandler<GetTopRatedProductsQuery, IReadOnlyList<TopRatedProductDto>> handler,
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
        => Ok(await handler.HandleAsync(new GetTopRatedProductsQuery(limit), cancellationToken));

    [HttpPost("{reviewId:guid}/reply")]
    [RequirePermission(Permission.ManageReviews)]
    public async Task<ActionResult<ReviewDto>> Reply(
        Guid reviewId,
        [FromBody] ReplyBody body,
        [FromServices] ICommandHandler<ReplyToReviewCommand, ReviewDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new ReplyToReviewCommand(reviewId, body.Reply), cancellationToken));

    [HttpPost("{reviewId:guid}/moderate")]
    [RequirePermission(Permission.ManageReviews)]
    public async Task<ActionResult<ReviewDto>> Moderate(
        Guid reviewId,
        [FromBody] ModerateBody body,
        [FromServices] ICommandHandler<ModerateReviewCommand, ReviewDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(
            new ModerateReviewCommand(reviewId, body.AdminLoved, body.AdminResolved), cancellationToken));

    [HttpDelete("{reviewId:guid}")]
    [RequirePermission(Permission.ManageReviews)]
    public async Task<IActionResult> Delete(
        Guid reviewId,
        [FromServices] ICommandHandler<DeleteReviewCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteReviewCommand(reviewId), cancellationToken);
        return NoContent();
    }
}

public sealed record ReplyBody(string? Reply);
public sealed record ModerateBody(bool? AdminLoved, bool? AdminResolved);
