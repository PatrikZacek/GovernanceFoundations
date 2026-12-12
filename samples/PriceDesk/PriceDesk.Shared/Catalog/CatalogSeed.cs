using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace PriceDesk.Shared.Catalog;

public static partial class CatalogSeed
{
    public static async Task InitializeAsync(CatalogDbFactory factory, string? seedPath, CancellationToken cancellationToken = default)
    {
        await using var database = factory.CreateDbContext();
        await database.Database.MigrateAsync(cancellationToken);
        if (await database.Products.AnyAsync(cancellationToken))
        {
            return;
        }

        var products = seedPath is null ? Defaults() : JsonSerializer.Deserialize<Product[]>(
            await File.ReadAllTextAsync(seedPath, cancellationToken), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (products is null || products.Length == 0 || products.Select(product => product.Id).Distinct().Count() != products.Length
            || products.Any(product => !IsValid(product)))
        {
            throw new InvalidDataException("Catalog seed needs unique SKUs, names, nonnegative costs and prices at or above cost.");
        }

        database.Products.AddRange(products);
        await database.SaveChangesAsync(cancellationToken);
    }

    private static bool IsValid(Product product) => product.Id is not null && SkuPattern().IsMatch(product.Id)
        && !string.IsNullOrWhiteSpace(product.Name) && product.Name.Length <= 120
        && product.CostCents >= 0 && product.PriceCents >= product.CostCents
        && product.PriceCents is > 0 and <= PriceChange.MaximumPriceCents && product.Version == 1;

    private static Product[] Defaults() =>
    [
        new() { Id = "GRINDER", Name = "Ruční mlýnek na kávu", CostCents = 120_000, PriceCents = 249_000 },
        new() { Id = "MUG", Name = "Keramický hrnek", CostCents = 18_000, PriceCents = 49_000 },
        new() { Id = "PACK", Name = "Městský batoh", CostCents = 90_000, PriceCents = 189_000 },
        new() { Id = "LAMP", Name = "Stolní lampa", CostCents = 60_000, PriceCents = 129_000 }
    ];

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{0,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex SkuPattern();
}
