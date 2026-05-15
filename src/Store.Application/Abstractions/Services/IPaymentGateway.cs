using Store.Domain.ValueObjects;

namespace Store.Application.Abstractions.Services;

public interface IPaymentGateway
{
    Task<PaymentGatewayResult> ChargeAsync(
        Money amount,
        string method,
        Guid orderId,
        CancellationToken cancellationToken);
}

public sealed record PaymentGatewayResult(
    bool Approved,
    string? TransactionId,
    string? RefusalReason);
