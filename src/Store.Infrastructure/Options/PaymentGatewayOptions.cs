namespace Store.Infrastructure.Options;

public enum FakePaymentMode
{
    AlwaysApprove,
    AlwaysRefuse,
    Random,
}

public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public FakePaymentMode Mode { get; set; } = FakePaymentMode.AlwaysApprove;
}
