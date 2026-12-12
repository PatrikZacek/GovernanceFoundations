using System.Collections.Immutable;
using System.Globalization;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Policies;

public sealed class PriceFacts(CatalogStore catalog) : IActionFactsProvider<PriceChange>
{
    public const string CurrentPrice = "priceCents";
    public const string Cost = "costCents";
    public const string Version = "version";

    public async ValueTask<FactsSnapshot> ReadAsync(PriceChange payload, TrustedPrincipal principal, CancellationToken ct)
    {
        var product = await catalog.FindAsync(payload.ProductId, ct);
        if (product is null)
        {
            return new FactsSnapshot("missing", ImmutableDictionary<string, string>.Empty);
        }
        return new FactsSnapshot(product.Version.ToString(CultureInfo.InvariantCulture),
            ImmutableDictionary<string, string>.Empty
                .Add(CurrentPrice, product.PriceCents.ToString(CultureInfo.InvariantCulture))
                .Add(Cost, product.CostCents.ToString(CultureInfo.InvariantCulture))
                .Add(Version, product.Version.ToString(CultureInfo.InvariantCulture)));
    }
}
