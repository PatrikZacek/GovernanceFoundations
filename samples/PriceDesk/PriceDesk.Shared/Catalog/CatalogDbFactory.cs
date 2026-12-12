using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PriceDesk.Shared.Catalog;

public sealed class CatalogDbFactory(string path) : IDbContextFactory<CatalogDb>
{
    public CatalogDb CreateDbContext()
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(path),
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 10
        };
        return new CatalogDb(new DbContextOptionsBuilder<CatalogDb>().UseSqlite(connection.ToString()).Options);
    }
}
