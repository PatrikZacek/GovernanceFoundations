using Microsoft.EntityFrameworkCore;

namespace PriceDesk.Shared.Catalog;

public sealed class CatalogDb(DbContextOptions<CatalogDb> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PriceReceipt> Receipts => Set<PriceReceipt>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var products = builder.Entity<Product>();
        products.ToTable("Products");
        products.HasKey(product => product.Id);
        products.Property(product => product.Version).IsConcurrencyToken();
        products.Property(product => product.Name).IsRequired();

        var receipts = builder.Entity<PriceReceipt>();
        receipts.ToTable("PriceReceipts");
        receipts.HasKey(receipt => receipt.OperationId);
        receipts.HasOne<Product>().WithMany().HasForeignKey(receipt => receipt.ProductId).OnDelete(DeleteBehavior.Restrict);
        receipts.HasIndex(receipt => receipt.ChangedAt);
        receipts.Property(receipt => receipt.ChangedAt)
            .HasConversion(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero));
    }
}
