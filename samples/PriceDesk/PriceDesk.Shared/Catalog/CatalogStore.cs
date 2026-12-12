using Microsoft.EntityFrameworkCore;

namespace PriceDesk.Shared.Catalog;

/// <summary>The business adapter shared by both apps: validated CAS write plus an atomic receipt.</summary>
public sealed class CatalogStore(CatalogDbFactory factory, TimeProvider time)
{
    private readonly SemaphoreSlim writes = new(1, 1);

    public async Task<List<Product>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var database = factory.CreateDbContext();
        return await database.Products.AsNoTracking().OrderBy(product => product.Name).ToListAsync(cancellationToken);
    }

    public async Task<Product?> FindAsync(string productId, CancellationToken cancellationToken = default)
    {
        await using var database = factory.CreateDbContext();
        return await database.Products.AsNoTracking().SingleOrDefaultAsync(product => product.Id == productId, cancellationToken);
    }

    public async Task<PriceReceipt?> ReceiptAsync(string operationId, CancellationToken cancellationToken = default)
    {
        await using var database = factory.CreateDbContext();
        return await database.Receipts.AsNoTracking().SingleOrDefaultAsync(receipt => receipt.OperationId == operationId, cancellationToken);
    }

    public async Task<List<PriceReceipt>> HistoryAsync(CancellationToken cancellationToken = default)
    {
        await using var database = factory.CreateDbContext();
        return await database.Receipts.AsNoTracking().OrderByDescending(receipt => receipt.ChangedAt).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<PriceWriteResult> ApplyAsync(PriceChange change, string operationId, string fingerprint,
        string actorId, CancellationToken cancellationToken = default)
    {
        if (!change.IsValid || string.IsNullOrWhiteSpace(operationId) || operationId.Length > 160)
        {
            return new PriceWriteResult(PriceWriteStatus.InvalidInput);
        }

        await writes.WaitAsync(cancellationToken);
        try
        {
            return await ApplyTransactionAsync(change, operationId, fingerprint, actorId, cancellationToken);
        }
        finally
        {
            writes.Release();
        }
    }

    private async Task<PriceWriteResult> ApplyTransactionAsync(PriceChange change, string operationId, string fingerprint,
        string actorId, CancellationToken cancellationToken)
    {
        await using var database = factory.CreateDbContext();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var receipt = await database.Receipts.AsNoTracking().SingleOrDefaultAsync(row => row.OperationId == operationId, cancellationToken);
        if (receipt is not null)
        {
            return receipt.Matches(change, fingerprint)
                ? new PriceWriteResult(PriceWriteStatus.Applied, receipt)
                : new PriceWriteResult(PriceWriteStatus.IdempotencyConflict);
        }

        var product = await database.Products.AsNoTracking().SingleOrDefaultAsync(row => row.Id == change.ProductId, cancellationToken);
        if (product is null)
        {
            return new PriceWriteResult(PriceWriteStatus.ProductNotFound);
        }
        if (product.Version != change.ExpectedVersion)
        {
            return new PriceWriteResult(PriceWriteStatus.VersionConflict);
        }
        if (change.NewPriceCents < product.CostCents)
        {
            return new PriceWriteResult(PriceWriteStatus.BelowCost);
        }

        var affected = await database.Products.Where(row => row.Id == change.ProductId && row.Version == change.ExpectedVersion)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PriceCents, change.NewPriceCents)
                .SetProperty(row => row.Version, row => row.Version + 1), cancellationToken);
        if (affected != 1)
        {
            return new PriceWriteResult(PriceWriteStatus.VersionConflict);
        }

        receipt = new PriceReceipt
        {
            OperationId = operationId,
            ProductId = product.Id,
            Fingerprint = fingerprint,
            ChangedBy = actorId,
            Note = change.Note,
            PreviousPriceCents = product.PriceCents,
            NewPriceCents = change.NewPriceCents,
            PreviousVersion = product.Version,
            ResultVersion = product.Version + 1,
            ChangedAt = time.GetUtcNow()
        };
        database.Receipts.Add(receipt);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PriceWriteResult(PriceWriteStatus.Applied, receipt);
    }
}
