using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Customers.Commands;
using Store.Application.Customers.Dtos;
using Store.Application.Customers.Queries;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/customers")]
public sealed class CustomersController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public CustomersController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<object>> Register(
        [FromBody] CreateCustomerCommand command,
        [FromServices] ICommandHandler<CreateCustomerCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpGet]
    [RequirePermission(Permission.ViewCustomers)]
    public async Task<ActionResult<PagedResponse<CustomerSummaryDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchCustomersQuery, PagedResult<CustomerSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        // Delete lógico (ADR-038): `status` = active|deleted|all (sem "inativo").
        var scope = AdminListStatusFilter.ParseScope(status);
        var query = new SearchCustomersQuery(search, page > 0 ? page : 1, pageSize > 0 ? pageSize : 20, scope);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    // Delete lógico (ADR-038): bloqueia login/compras, preserva pedidos. NÃO é
    // anonimização LGPD. Apenas Administrador (DeleteCustomers herdada só por ele).
    [HttpDelete("{id:guid}")]
    [RequirePermission(Permission.DeleteCustomers)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] string? reason,
        [FromServices] ICommandHandler<DeleteCustomerCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteCustomerCommand(id, reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [RequirePermission(Permission.DeleteCustomers)]
    public async Task<IActionResult> Restore(
        Guid id,
        [FromServices] ICommandHandler<RestoreCustomerCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RestoreCustomerCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<CustomerDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetCustomerByIdQuery, CustomerDto> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        var dto = await handler.HandleAsync(new GetCustomerByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateCustomerRequest request,
        [FromServices] ICommandHandler<UpdateCustomerCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        await handler.HandleAsync(new UpdateCustomerCommand(id, request.Name, request.Email, request.Phone), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/addresses")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<object>> AddAddress(
        Guid id,
        [FromBody] AddCustomerAddressRequest request,
        [FromServices] ICommandHandler<AddCustomerAddressCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        var command = new AddCustomerAddressCommand(
            id,
            request.Street,
            request.Number,
            request.Complement,
            request.Neighborhood,
            request.City,
            request.State,
            request.ZipCode,
            request.Country,
            request.IsPrimary);
        var addressId = await handler.HandleAsync(command, cancellationToken);
        return Created($"/api/customers/{id}/addresses/{addressId}", new { addressId });
    }

    [HttpPatch("{id:guid}/addresses/{addressId:guid}/main")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<IActionResult> SetMainAddress(
        Guid id,
        Guid addressId,
        [FromServices] ICommandHandler<SetMainAddressCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        await handler.HandleAsync(new SetMainAddressCommand(id, addressId), cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/addresses/{addressId:guid}")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<IActionResult> UpdateAddress(
        Guid id,
        Guid addressId,
        [FromBody] AddCustomerAddressRequest request,
        [FromServices] ICommandHandler<UpdateCustomerAddressCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        await handler.HandleAsync(
            new UpdateCustomerAddressCommand(
                id, addressId,
                request.Street, request.Number, request.Complement, request.Neighborhood,
                request.City, request.State, request.ZipCode, request.Country),
            cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/addresses/{addressId:guid}")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<IActionResult> RemoveAddress(
        Guid id,
        Guid addressId,
        [FromServices] ICommandHandler<RemoveCustomerAddressCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(id)) return Forbid();
        await handler.HandleAsync(new RemoveCustomerAddressCommand(id, addressId), cancellationToken);
        return NoContent();
    }

    [HttpGet("{customerId:guid}/orders")]
    [Authorize(Policy = "CustomerOrAdmin")]
    public async Task<ActionResult<PagedResponse<OrderSummaryDto>>> ListOrders(
        Guid customerId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListCustomerOrdersQuery, PagedResult<OrderSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        if (!IsSelfOrAdmin(customerId)) return Forbid();
        var query = new ListCustomerOrdersQuery(customerId, page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    // Staff só bypassa o ownership se a role enxerga clientes (Logística não).
    private bool IsSelfOrAdmin(Guid resourceCustomerId) =>
        User.HasPermission(Permission.ViewCustomers) || _currentUser.UserId == resourceCustomerId;
}

public sealed record UpdateCustomerRequest(string Name, string Email, string? Phone);

public sealed record AddCustomerAddressRequest(
    string Street,
    string Number,
    string? Complement,
    string Neighborhood,
    string City,
    string State,
    string ZipCode,
    string Country,
    bool IsPrimary);
