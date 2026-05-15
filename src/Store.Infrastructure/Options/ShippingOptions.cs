namespace Store.Infrastructure.Options;

public sealed class ShippingOptions
{
    public const string SectionName = "Shipping";

    public decimal BaseCost { get; set; } = 15m;
    public decimal PerItemCost { get; set; } = 5m;
    public int FreeAboveQuantity { get; set; } = 10;
    public string Currency { get; set; } = "BRL";
    public int EstimatedDays { get; set; } = 7;
}
