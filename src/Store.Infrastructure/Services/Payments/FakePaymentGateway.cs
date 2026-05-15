using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Payments;

internal sealed class FakePaymentGateway : IPaymentGateway
{
    private readonly IOptionsMonitor<PaymentGatewayOptions> _options;

    public FakePaymentGateway(IOptionsMonitor<PaymentGatewayOptions> options)
    {
        _options = options;
    }

    public Task<PaymentGatewayResult> ChargeAsync(
        Money amount,
        string method,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var transactionId = $"FAKE-{Guid.NewGuid():N}";
        var approved = ResolveApproval(_options.CurrentValue.Mode);

        return Task.FromResult(approved
            ? new PaymentGatewayResult(true, transactionId, null)
            : new PaymentGatewayResult(false, transactionId, "Cartão recusado pela emissora (fake)."));
    }

    private static bool ResolveApproval(FakePaymentMode mode) => mode switch
    {
        FakePaymentMode.AlwaysApprove => true,
        FakePaymentMode.AlwaysRefuse => false,
        FakePaymentMode.Random => Random.Shared.Next(0, 2) == 1,
        _ => true,
    };
}
