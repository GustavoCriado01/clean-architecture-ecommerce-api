using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Payments.Commands;
using Store.Domain.Customers;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.UnitTests.Application._Infra;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Payments;

/// <summary>
/// Reconciliação de cobrança (ADR-039): cobrança incerta (timeout/transitório) NÃO
/// aprova nem recusa — fica pendente, sinalizada e com issue aberta.
/// </summary>
public sealed class PaymentReconciliationTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreditCardCharge_Transient_FlagsReconciliation_DoesNotApprove()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-REC", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        // Cobrança fica incerta: o vault lança erro transitório (timeout simulado).
        _host.Vault
            .ChargeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<VaultChargeResult>>(_ => throw new TransientIntegrationException("timeout do provider"));

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        var paymentId = await handler.HandleAsync(
            new CreatePaymentCommand(
                order.Id,
                "CreditCard",
                CardData: new CreditCardData("Ana", "4111111111111111", 12, DateTime.UtcNow.Year + 1),
                Cvv: "123"),
            default);

        var payment = await _host.Payments.GetByIdAsync(paymentId, default);
        payment!.Status.Should().Be(PaymentStatus.Pending);
        payment.RequiresReconciliation.Should().BeTrue();
        payment.ReconciliationReason.Should().NotBeNullOrEmpty();

        // Pedido NÃO foi pago e a issue de reconciliação foi aberta.
        order.Status.Should().NotBe(OrderStatus.Paid);
        _host.OperationalIssues.Received().Add(Arg.Is<OrderOperationalIssue>(
            i => i.IssueType == OperationalIssueType.PaymentReconciliationRequired));
    }
}
