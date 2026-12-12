namespace PriceDesk.Shared.Catalog;

public enum PriceWriteStatus
{
    Applied,
    InvalidInput,
    ProductNotFound,
    BelowCost,
    VersionConflict,
    IdempotencyConflict
}

public sealed record PriceWriteResult(PriceWriteStatus Status, PriceReceipt? Receipt = null);
