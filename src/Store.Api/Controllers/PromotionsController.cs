using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Promotions.Commands;
using Store.Application.Promotions.Dtos;
using Store.Application.Promotions.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Módulo Promoções (ADR-050): banners da vitrine (hero/faixas/modal) e curadoria
/// das seções da home. Edição administrativa exige permissão; há endpoints públicos
/// enxutos para o storefront consumir sem autenticação.
/// </summary>
[ApiController]
[Route("api/promotions")]
[RequirePermission(Permission.ViewPromotions)]
public sealed class PromotionsController : ControllerBase
{
    // ---- Público (storefront) ----------------------------------------------

    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicPromotionsDto>> GetPublic(
        [FromServices] IQueryHandler<GetPublicPromotionsQuery, PublicPromotionsDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetPublicPromotionsQuery(), cancellationToken));

    [HttpGet("public/featured")]
    [AllowAnonymous]
    public async Task<ActionResult<FeaturedSectionsDto>> GetPublicFeatured(
        [FromServices] IQueryHandler<GetFeaturedSectionsQuery, FeaturedSectionsDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetFeaturedSectionsQuery(), cancellationToken));

    // ---- Banners (admin) ----------------------------------------------------

    [HttpGet("banners")]
    public async Task<ActionResult<IReadOnlyList<BannerDto>>> ListBanners(
        [FromServices] IQueryHandler<ListBannersQuery, IReadOnlyList<BannerDto>> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new ListBannersQuery(), cancellationToken));

    [HttpGet("banners/{id:guid}")]
    public async Task<ActionResult<BannerDto>> GetBanner(
        Guid id,
        [FromServices] IQueryHandler<GetBannerByIdQuery, BannerDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetBannerByIdQuery(id), cancellationToken));

    [HttpPost("banners")]
    [RequirePermission(Permission.ManagePromotions)]
    public async Task<ActionResult<object>> CreateBanner(
        [FromBody] CreateBannerCommand command,
        [FromServices] ICommandHandler<CreateBannerCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return Created($"/api/promotions/banners/{id}", new { id });
    }

    [HttpPut("banners/{id:guid}")]
    [RequirePermission(Permission.ManagePromotions)]
    public async Task<ActionResult<BannerDto>> UpdateBanner(
        Guid id,
        [FromBody] UpdateBannerCommand command,
        [FromServices] ICommandHandler<UpdateBannerCommand, BannerDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(command with { Id = id }, cancellationToken));

    [HttpDelete("banners/{id:guid}")]
    [RequirePermission(Permission.ManagePromotions)]
    public async Task<IActionResult> DeleteBanner(
        Guid id,
        [FromServices] ICommandHandler<DeleteBannerCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteBannerCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("banners/{id:guid}/image")]
    [RequirePermission(Permission.ManagePromotions)]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<BannerDto>> UploadBannerImage(
        Guid id,
        IFormFile file,
        [FromServices] ICommandHandler<UploadBannerImageCommand, BannerDto> handler,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Arquivo é obrigatório." });

        await using var stream = file.OpenReadStream();
        var command = new UploadBannerImageCommand(id, stream, file.FileName, file.ContentType);
        return Ok(await handler.HandleAsync(command, cancellationToken));
    }

    // ---- Curadoria das seções (admin) --------------------------------------

    [HttpGet("featured")]
    public async Task<ActionResult<FeaturedSectionsDto>> GetFeatured(
        [FromServices] IQueryHandler<GetFeaturedSectionsQuery, FeaturedSectionsDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetFeaturedSectionsQuery(), cancellationToken));

    [HttpPut("featured")]
    [RequirePermission(Permission.ManagePromotions)]
    public async Task<IActionResult> SetFeatured(
        [FromBody] SetFeaturedProductsCommand command,
        [FromServices] ICommandHandler<SetFeaturedProductsCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(command, cancellationToken);
        return NoContent();
    }
}
