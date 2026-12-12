using PriceDesk.Shared.Catalog;
using PriceDesk.Shared.Web;

namespace PriceDesk.Plain;

public static class PlainApplication
{
    public static async Task<WebApplication> CreateAsync(string[] args, string? dataDirectory = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        DeskWeb.Configure(builder, "plain", 5081, dataDirectory);
        var app = builder.Build();
        DeskWeb.Map(app, governed: false);
        app.MapPost("/api/changes", (ChangeRequest request, HttpContext context, CatalogStore catalog, CancellationToken ct)
            => ApplyAsync(request, DeskIdentity.Read(context)!, catalog, fromAi: false, ct));
        app.MapPost("/api/ai/changes", (ChangeRequest request, HttpContext context, CatalogStore catalog, CancellationToken ct)
            => ApplyAsync(request, DeskIdentity.Read(context)!, catalog, fromAi: true, ct));
        await DeskWeb.InitializeAsync(app);
        return app;
    }
    private static async Task<IResult> ApplyAsync(ChangeRequest request, string actor, CatalogStore catalog, bool fromAi, CancellationToken ct)
    {
            if (!request.IsValid)
            {
                return Results.BadRequest(new DeskReply("InvalidInput", "Vyplň produkt, cenu a důvod o délce 5 až 300 znaků."));
            }
            var change = request.Change.Normalize();
            var result = await catalog.ApplyAsync(change, (fromAi ? "ai:" : "human:") + actor + ":" + request.IdempotencyKey,
                change.Fingerprint(), fromAi ? "pricing-assistant/" + actor : actor, ct);
            return result.Status switch
            {
                PriceWriteStatus.Applied => Results.Ok(new DeskReply("Applied", "Cena je uložena. Tato aplikace nemá schvalovací workflow.", result.Receipt)),
                PriceWriteStatus.BelowCost => Results.BadRequest(new DeskReply("BelowCost", "Cena nesmí být nižší než nákupní cena.")),
                PriceWriteStatus.ProductNotFound => Results.NotFound(new DeskReply("ProductNotFound", "Produkt neexistuje.")),
                _ => Results.Conflict(new DeskReply(result.Status.ToString(), "Změna nebyla uložena. Obnov katalog a zkontroluj aktuální cenu."))
            };
    }
}
