namespace PriceDesk.Shared.Catalog;

public sealed class PriceReceipt
{
    public required string OperationId { get; set; }
    public required string ProductId { get; set; }
    public required string Fingerprint { get; set; }
    public required string ChangedBy { get; set; }
    public required string Note { get; set; }
    public long PreviousPriceCents { get; set; }
    public long NewPriceCents { get; set; }
    public long PreviousVersion { get; set; }
    public long ResultVersion { get; set; }
    public DateTimeOffset ChangedAt { get; set; }

    public bool Matches(PriceChange change, string fingerprint) => Fingerprint == fingerprint
        && ProductId == change.ProductId && NewPriceCents == change.NewPriceCents
        && PreviousVersion == change.ExpectedVersion && Note == change.Note;
}
