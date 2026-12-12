using Microsoft.EntityFrameworkCore.Design;

namespace PriceDesk.Shared.Catalog;

public sealed class CatalogDesignFactory : IDesignTimeDbContextFactory<CatalogDb>
{
    public CatalogDb CreateDbContext(string[] args) => new CatalogDbFactory("pricedesk-design.db").CreateDbContext();
}
