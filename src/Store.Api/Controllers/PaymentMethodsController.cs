using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.PaymentMethods.Commands;
using Store.Application.PaymentMethods.Dtos;
using Store.Application.PaymentMethods.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Endpoints de cartões salvos. Nenhum endpoint expõe <c>AliasToken</c>,
/// <c>cardNumber</c> ou <c>cvv</c> (ADR-020).
/// </summary>
[ApiController]
[Route("api/payment-methods")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class PaymentMethodsController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public PaymentMethodsController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    private bool IsAdmin() =>
        string.Equals(_currentUser.UserRole, "Admin", StringComparison.OrdinalIgnoreCase);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SavedPaymentMethodDto>>> List(
        [FromQuery] Guid? customerId,
        [FromServices] IQueryHandler<ListPaymentMethodsQuery, IReadOnlyList<SavedPaymentMethodDto>> handler,
        CancellationToken cancellationToken)
    {
        // Anti-IDOR: ?customerId= só pode ser usado por Admin. Customer enxerga
        // apenas os próprios cartões.
        var owner = IsAdmin() ? (customerId ?? _currentUser.UserId) : _currentUser.UserId;
        if (owner is null) return Forbid();

        var result = await handler.HandleAsync(new ListPaymentMethodsQuery(owner.Value), cancellationToken);
        return Ok(result);
    }

    public sealed record SavePaymentMethodRequest(
        string CardholderName,
        string CardNumber,
        int ExpirationMonth,
        int ExpirationYear,
        bool? IsDefault);

    [HttpPost]
    public async Task<ActionResult<object>> Save(
        [FromBody] SavePaymentMethodRequest body,
        [FromServices] ICommandHandler<SavePaymentMethodCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();

        var command = new SavePaymentMethodCommand(
            _currentUser.UserId.Value,
            body.CardholderName,
            body.CardNumber,
            body.ExpirationMonth,
            body.ExpirationYear,
            body.IsDefault ?? false);

        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(List), new { }, new { id });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromServices] ICommandHandler<DeletePaymentMethodCommand> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();

        await handler.HandleAsync(
            new DeletePaymentMethodCommand(id, _currentUser.UserId.Value, IsAdmin()),
            cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/default")]
    public async Task<IActionResult> SetDefault(
        Guid id,
        [FromServices] ICommandHandler<SetDefaultPaymentMethodCommand> handler,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is null) return Forbid();

        await handler.HandleAsync(
            new SetDefaultPaymentMethodCommand(id, _currentUser.UserId.Value, IsAdmin()),
            cancellationToken);
        return NoContent();
    }
}
