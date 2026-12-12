using Governance.Abstractions.Abstractions;
using Governance.Core.Hosting;
using Governance.Persistence.Sqlite.Storage;
using PriceDesk.Governed.Execution;
using PriceDesk.Governed.Policies;
using PriceDesk.Governed.Security;
using PriceDesk.Governed.Workflow;
using PriceDesk.Shared.Catalog;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed;

public static class GovernedApplication
{
    public const string ActionType = "catalog.change-price";

    public static async Task<WebApplication> CreateAsync(string[] args, string? dataDirectory = null, IGovernanceFaults? faults = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var directory = DeskWeb.Configure(builder, "governed", 5082, dataDirectory);
        builder.Services.AddScoped<DeskPrincipal>();
        builder.Services.AddScoped<ITrustedPrincipalAccessor>(services => services.GetRequiredService<DeskPrincipal>());
        builder.Services.AddSingleton<IGovernanceAuthorizationService, PriceAuthorization>();
        builder.Services.AddTransient<PriceValidator>();
        builder.Services.AddTransient<PriceFacts>();
        builder.Services.AddTransient<PricePolicy>();
        builder.Services.AddTransient<PriceExecutor>();
        builder.Services.AddTransient<PriceVerifier>();
        builder.Services.AddTransient<PriceReconciler>();
        builder.Services.AddScoped<PriceCommands>();
        if (faults is not null)
        {
            builder.Services.AddSingleton(faults);
        }
        builder.Services.AddGovernance(model => model.ModelVersion("pricedesk/1")
            .Action<PriceChange>(ActionType, 1)
            .ValidateWith<PriceValidator>().FactsWith<PriceFacts>().RequireCapability(PriceAuthorization.ProposeCapability)
            .UsePolicy<PricePolicy>("price-safety", "1", mayRequireApproval: true)
            .Approval(PriceAuthorization.ApproveCapability, TimeSpan.FromHours(1))
            .ExecuteWith<PriceExecutor>("1").VerifyWith<PriceVerifier>().ReconcileWith<PriceReconciler>());
        var governancePath = Path.Combine(directory, "governance.db");
        builder.Services.AddGovernanceSqlite(governancePath);
        builder.Services.AddSingleton(new RuntimeDbFactory(governancePath));
        builder.Services.AddSingleton<PriceRequestQuery>();

        var app = builder.Build();
        DeskWeb.Map(app, governed: true);
        app.MapGet("/api/requests", (PriceRequestQuery query, CancellationToken ct) => query.ListAsync(ct));
        app.MapPost("/api/changes", (ChangeRequest request, HttpContext context, PriceCommands commands, CancellationToken ct)
            => SubmitAsync(request, context, commands, fromAi: false, ct));
        app.MapPost("/api/ai/changes", (ChangeRequest request, HttpContext context, PriceCommands commands, CancellationToken ct)
            => SubmitAsync(request, context, commands, fromAi: true, ct));
        app.MapPost("/api/requests/{id:guid}/approve", (Guid id, ApprovalInput input, HttpContext context, PriceCommands commands, CancellationToken ct)
            => DecideAsync(id, input, context, commands, approve: true, ct));
        app.MapPost("/api/requests/{id:guid}/reject", (Guid id, ApprovalInput input, HttpContext context, PriceCommands commands, CancellationToken ct)
            => DecideAsync(id, input, context, commands, approve: false, ct));
        app.MapPost("/api/requests/{id:guid}/execute", async (Guid id, HttpContext context, PriceCommands commands, CancellationToken ct)
            => PriceReplies.From(await commands.ExecuteAsync(id, DeskIdentity.Read(context)!, ct)));
        app.MapGet("/api/requests/{id:guid}/history", (Guid id, HttpContext context, PriceCommands commands, CancellationToken ct)
            => commands.HistoryAsync(id, DeskIdentity.Read(context)!, ct));
        await DeskWeb.InitializeAsync(app);
        return app;
    }

    private static async Task<IResult> SubmitAsync(ChangeRequest request, HttpContext context, PriceCommands commands, bool fromAi, CancellationToken ct)
    {
        if (!request.IsValid)
        {
            return Results.BadRequest(new DeskReply("InvalidInput", "Zkontroluj produkt, cenu, důvod a platnost návrhu (nejvýše 24 hodin)."));
        }
        return PriceReplies.From(await commands.SubmitAsync(request, DeskIdentity.Read(context)!, fromAi, ct));
    }

    private static async Task<IResult> DecideAsync(Guid id, ApprovalInput input, HttpContext context, PriceCommands commands, bool approve, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length is < 5 or > 300)
        {
            return Results.BadRequest(new DeskReply("InvalidReason", "Uveď důvod rozhodnutí o délce 5 až 300 znaků."));
        }
        return PriceReplies.From(await commands.DecideAsync(id, input, DeskIdentity.Read(context)!, approve, ct));
    }
}
