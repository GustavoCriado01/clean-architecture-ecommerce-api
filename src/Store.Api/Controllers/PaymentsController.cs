using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;
using Store.Application.Payments.Commands;
using Store.Application.Payments.Dtos;
using Store.Application.Payments.Queries;
using Store.Domain.Payments;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class PaymentsController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public PaymentsController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpPost]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreatePaymentCommand command,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> orderQuery,
        [FromServices] ICommandHandler<CreatePaymentCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin"))
        {
            var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(command.OrderId), cancellationToken);
            if (_currentUser.UserId != order.CustomerId) return Forbid();
        }
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPost("{id:guid}/simulate-approval")]
    [RequirePermission(Permission.ManagePayments)]
    public async Task<IActionResult> SimulateApproval(
        Guid id,
        [FromServices] ICommandHandler<SimulatePaymentApprovalCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SimulatePaymentApprovalCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/simulate-refusal")]
    [RequirePermission(Permission.ManagePayments)]
    public async Task<IActionResult> SimulateRefusal(
        Guid id,
        [FromBody] SimulateRefusalRequest request,
        [FromServices] ICommandHandler<SimulatePaymentRefusalCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SimulatePaymentRefusalCommand(id, request.Reason), cancellationToken);
        return NoContent();
    }

    [HttpGet]
    [RequirePermission(Permission.ViewPayments)]
    public async Task<ActionResult<PagedResponse<PaymentDto>>> Search(
        [FromQuery] PaymentStatus? status,
        [FromQuery] Guid? orderId,
        [FromQuery] string? orderNumber,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchPaymentsQuery, PagedResult<PaymentDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchPaymentsQuery(
            status,
            orderId,
            dateFrom,
            dateTo,
            orderNumber,
            page > 0 ? page : 1,
            pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetPaymentByIdQuery, PaymentDto> handler,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> orderQuery,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetPaymentByIdQuery(id), cancellationToken);
        // Staff só bypassa o ownership se a role enxerga pagamentos (Logística não).
        if (!User.HasPermission(Permission.ViewPayments))
        {
            var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(dto.OrderId), cancellationToken);
            if (_currentUser.UserId != order.CustomerId) return Forbid();
        }
        return Ok(dto);
    }
}

public sealed record SimulateRefusalRequest(string Reason);
