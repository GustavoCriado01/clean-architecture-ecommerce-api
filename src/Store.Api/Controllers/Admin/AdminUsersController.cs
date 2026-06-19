using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Admin.Commands;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Queries;
using Store.Domain.Admin;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Gestão de usuários administrativos (equipe/acessos). Restrito a Administrator
/// via <see cref="Permission.ManageAdminUsers"/>. Não há exclusão física —
/// preferimos desativação. A senha é sempre temporária (gerada) e exibida uma vez.
/// </summary>
[ApiController]
[Route("api/admin/users")]
[RequirePermission(Permission.ManageAdminUsers)]
public sealed class AdminUsersController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> List(
        [FromServices] IQueryHandler<ListAdminUsersQuery, IReadOnlyList<AdminUserDto>> handler,
        CancellationToken cancellationToken)
    {
        var users = await handler.HandleAsync(new ListAdminUsersQuery(), cancellationToken);
        return Ok(users);
    }

    [HttpPost]
    public async Task<ActionResult<AdminUserCreatedDto>> Create(
        [FromBody] CreateAdminUserCommand command,
        [FromServices] ICommandHandler<CreateAdminUserCommand, AdminUserCreatedDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(List), new { }, result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateAdminUserRequest request,
        [FromServices] ICommandHandler<UpdateAdminUserCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new UpdateAdminUserCommand(id, request.Name, request.Email, request.Role),
            cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/activate")]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<SetAdminUserActiveCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SetAdminUserActiveCommand(id, true), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<SetAdminUserActiveCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SetAdminUserActiveCommand(id, false), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<AdminPasswordResetDto>> ResetPassword(
        Guid id,
        [FromServices] ICommandHandler<ResetAdminPasswordCommand, AdminPasswordResetDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ResetAdminPasswordCommand(id), cancellationToken);
        return Ok(result);
    }
}

public sealed record UpdateAdminUserRequest(string Name, string Email, AdminRole Role);
