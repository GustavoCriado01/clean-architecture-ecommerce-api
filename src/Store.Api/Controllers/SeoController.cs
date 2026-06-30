using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Seo;
using Store.Application.Seo.Commands;
using Store.Application.Seo.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// SEO / metadados das páginas do storefront (ADR-051): título, descrição e imagem
/// Open Graph por página. Edição administrativa exige permissão; há um GET público
/// para o storefront aplicar a meta sem autenticação.
/// </summary>
[ApiController]
[Route("api/seo")]
[RequirePermission(Permission.ManageSeo)]
public sealed class SeoController : ControllerBase
{
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<SeoSettingsDto>> GetPublic(
        [FromServices] IQueryHandler<GetSeoSettingsQuery, SeoSettingsDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetSeoSettingsQuery(), cancellationToken));

    [HttpGet]
    public async Task<ActionResult<SeoSettingsDto>> Get(
        [FromServices] IQueryHandler<GetSeoSettingsQuery, SeoSettingsDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(new GetSeoSettingsQuery(), cancellationToken));

    [HttpPut("{pageKey}")]
    public async Task<ActionResult<SeoSettingDto>> Upsert(
        string pageKey,
        [FromBody] UpsertSeoSettingCommand command,
        [FromServices] ICommandHandler<UpsertSeoSettingCommand, SeoSettingDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(command with { PageKey = pageKey }, cancellationToken));
}
