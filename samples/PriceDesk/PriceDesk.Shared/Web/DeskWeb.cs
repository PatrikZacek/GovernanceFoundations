using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PriceDesk.Shared.Ai;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Shared.Web;

public static class DeskWeb
{
    public static string Configure(WebApplicationBuilder builder, string mode, int port, string? dataDirectory)
    {
        builder.WebHost.UseUrls(builder.Configuration["urls"] ?? $"http://127.0.0.1:{port}");
        var directory = Path.GetFullPath(dataDirectory ?? builder.Configuration["DataPath"]
            ?? Path.Combine(AppContext.BaseDirectory, "data", mode));
        Directory.CreateDirectory(directory);
        builder.Services.AddSingleton(new CatalogDbFactory(Path.Combine(directory, "catalog.db")));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<CatalogStore>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        });
        var ai = new OllamaSettings(builder.Configuration["Ollama:Model"], builder.Configuration["Ollama:Url"]);
        builder.Services.AddSingleton(ai);
        builder.Services.AddHttpClient<OllamaPricePlanner>(client => client.Timeout = TimeSpan.FromSeconds(90));
        return directory;
    }

    public static async Task InitializeAsync(WebApplication app)
    {
        await CatalogSeed.InitializeAsync(app.Services.GetRequiredService<CatalogDbFactory>(), app.Configuration["Catalog:SeedPath"]);
    }

    public static void Map(WebApplication app, bool governed)
    {
        app.Use(async (context, next) =>
        {
            // A freely selectable demo actor is only appropriate on the loopback interface.
            if (context.Connection.RemoteIpAddress is { } address && !IPAddress.IsLoopback(address))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            if (context.Request.Path.StartsWithSegments("/api") && DeskIdentity.Read(context) is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new DeskReply("UnknownActor", "Vyber Alici nebo Boba v horní liště."));
                return;
            }
            // Prevent cross-origin browser forms from issuing commands to the local demo.
            if (context.Request.Method == "POST" && (!context.Request.HasJsonContentType()
                || context.Request.Headers["Sec-Fetch-Site"] == "cross-site"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            await next(context);
        });

        app.MapGet("/", () => Asset("index.html", "text/html; charset=utf-8"));
        app.MapGet("/app.css", () => Asset("app.css", "text/css; charset=utf-8"));
        app.MapGet("/app.js", () => Asset("app.js", "text/javascript; charset=utf-8"));
        app.MapGet("/api/info", (OllamaSettings ai) => new
        {
            governed,
            mode = governed ? "S Governance Foundation" : "Bez Governance Foundation",
            aiEnabled = ai.Enabled,
            aiModel = ai.Model,
            currency = "CZK"
        });
        app.MapGet("/api/products", (CatalogStore catalog, CancellationToken ct) => catalog.ListAsync(ct));
        app.MapGet("/api/receipts", (CatalogStore catalog, CancellationToken ct) => catalog.HistoryAsync(ct));
        app.MapGet("/api/export", async (CatalogStore catalog, CancellationToken ct) =>
        {
            var lines = (await catalog.ListAsync(ct)).Select(product => string.Join(';',
                Csv(product.Id), Csv(product.Name),
                (product.PriceCents / 100m).ToString("0.00", CultureInfo.InvariantCulture), "CZK", product.Version));
            var content = "sku;name;price;currency;version\r\n" + string.Join("\r\n", lines);
            return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(content)).ToArray(), "text/csv", "prices.csv");
        });
        app.MapPost("/api/ai/proposals", async (AiInput input, CatalogStore catalog, OllamaPricePlanner planner, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.Prompt) || input.Prompt.Length > 2000)
            {
                return Results.BadRequest(new DeskReply("InvalidPrompt", "Zadej instrukci do 2000 znaků."));
            }
            try
            {
                return Results.Ok(await planner.PlanAsync(input.Prompt, await catalog.ListAsync(ct), ct));
            }
            catch (AiUnavailableException exception)
            {
                return Results.Json(new DeskReply("AiUnavailable", exception.Message), statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
    }

    private static IResult Asset(string name, string contentType)
    {
        var stream = typeof(DeskWeb).Assembly.GetManifestResourceStream($"PriceDesk.Shared.Web.Assets.{name}")
            ?? throw new InvalidOperationException($"Missing embedded UI asset: {name}");
        return Results.Stream(stream, contentType);
    }

    private static string Csv(string value)
    {
        var safe = value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }
}
