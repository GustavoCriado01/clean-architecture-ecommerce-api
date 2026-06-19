using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Settings.Commands;
using Store.Application.Settings.Dtos;
using Store.Application.Settings.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Identidade visual white-label da loja (nome, logo, banner da home, cores,
/// contatos), usada nos e-mails e no storefront. Linha única.
/// Leitura/edição administrativa exige admin; há um GET público enxuto para o
/// storefront consumir logo/banner/cores sem autenticação.
/// </summary>
[ApiController]
[Route("api/store-settings")]
[RequirePermission(Permission.ManageSettings)]
public sealed class StoreSettingsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StoreSettingsDto>> Get(
        [FromServices] IQueryHandler<GetStoreSettingsQuery, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetStoreSettingsQuery(), cancellationToken);
        return Ok(dto);
    }

    /// <summary>Identidade pública (storefront): nome, logo, banner e cores.</summary>
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicStoreSettingsDto>> GetPublic(
        [FromServices] IQueryHandler<GetPublicStoreSettingsQuery, PublicStoreSettingsDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetPublicStoreSettingsQuery(), cancellationToken);
        return Ok(dto);
    }

    [HttpPut]
    public async Task<ActionResult<StoreSettingsDto>> Update(
        [FromBody] UpdateStoreSettingsCommand command,
        [FromServices] ICommandHandler<UpdateStoreSettingsCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(command, cancellationToken);
        return Ok(dto);
    }

    // ---- Assets visuais (logo / banner da home) -----------------------------

    [HttpPost("logo")]
    [RequestSizeLimit(20_000_000)]
    public Task<ActionResult<StoreSettingsDto>> UploadLogo(
        IFormFile file,
        [FromServices] ICommandHandler<UploadStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
        => UploadAssetAsync(StoreAssetType.Logo, file, handler, cancellationToken);

    [HttpDelete("logo")]
    public Task<ActionResult<StoreSettingsDto>> RemoveLogo(
        [FromServices] ICommandHandler<RemoveStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
        => RemoveAssetAsync(StoreAssetType.Logo, handler, cancellationToken);

    [HttpPost("home-hero")]
    [RequestSizeLimit(20_000_000)]
    public Task<ActionResult<StoreSettingsDto>> UploadHomeHero(
        IFormFile file,
        [FromServices] ICommandHandler<UploadStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
        => UploadAssetAsync(StoreAssetType.HomeHero, file, handler, cancellationToken);

    [HttpDelete("home-hero")]
    public Task<ActionResult<StoreSettingsDto>> RemoveHomeHero(
        [FromServices] ICommandHandler<RemoveStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
        => RemoveAssetAsync(StoreAssetType.HomeHero, handler, cancellationToken);

    private async Task<ActionResult<StoreSettingsDto>> UploadAssetAsync(
        StoreAssetType asset,
        IFormFile file,
        ICommandHandler<UploadStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Arquivo é obrigatório." });

        await using var stream = file.OpenReadStream();
        var command = new UploadStoreAssetCommand(asset, stream, file.FileName, file.ContentType);
        var dto = await handler.HandleAsync(command, cancellationToken);
        return Ok(dto);
    }

    private async Task<ActionResult<StoreSettingsDto>> RemoveAssetAsync(
        StoreAssetType asset,
        ICommandHandler<RemoveStoreAssetCommand, StoreSettingsDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new RemoveStoreAssetCommand(asset), cancellationToken);
        return Ok(dto);
    }
}
