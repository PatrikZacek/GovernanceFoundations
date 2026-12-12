namespace PriceDesk.Shared.Catalog;

public sealed class Product
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public long CostCents { get; set; }
    public long PriceCents { get; set; }
    public long Version { get; set; } = 1;
}
