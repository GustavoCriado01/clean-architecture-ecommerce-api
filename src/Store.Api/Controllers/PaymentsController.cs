using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;
using Store.Application.Payments.Commands;
using Store.Application.Payments.Dtos;
using Store.Application.Payments.Queries;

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
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> SimulateApproval(
        Guid id,
        [FromServices] ICommandHandler<SimulatePaymentApprovalCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SimulatePaymentApprovalCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/simulate-refusal")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> SimulateRefusal(
        Guid id,
        [FromBody] SimulateRefusalRequest request,
        [FromServices] ICommandHandler<SimulatePaymentRefusalCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SimulatePaymentRefusalCommand(id, request.Reason), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetPaymentByIdQuery, PaymentDto> handler,
        [FromServices] IQueryHandler<GetOrderByIdQuery, OrderDto> orderQuery,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetPaymentByIdQuery(id), cancellationToken);
        if (!User.IsInRole("Admin"))
        {
            var order = await orderQuery.HandleAsync(new GetOrderByIdQuery(dto.OrderId), cancellationToken);
            if (_currentUser.UserId != order.CustomerId) return Forbid();
        }
        return Ok(dto);
    }
}

public sealed record SimulateRefusalRequest(string Reason);
