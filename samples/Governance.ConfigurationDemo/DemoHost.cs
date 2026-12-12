using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.ConfigurationDemo.Domain;
using Governance.Core;
using Governance.Core.Hosting;
using Governance.Core.Model;
using Governance.Persistence.Sqlite.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Governance.ConfigurationDemo;

public static class DemoHost
{
    public static IHost Create(
string directory,
TimeProvider? time = null,
IGovernanceFaults? faults = null,
DemoBehavior? behavior = null,
DemoAuthorization? authorization = null,
string modelVersion = "configuration-demo/1",
IGovernanceStore? store = null
)
    {
        var b = Host.CreateApplicationBuilder();
        b.Logging.ClearProviders();
        b.Services.AddSingleton(time ?? TimeProvider.System);
        b.Services.AddSingleton<IGovernanceFaults>(faults ?? new NoGovernanceFaults());
        b.Services.AddSingleton(behavior ?? new DemoBehavior());
        b.Services.AddSingleton(authorization ?? new DemoAuthorization());
        b.Services.AddSingleton<IGovernanceAuthorizationService>(s => s.GetRequiredService<DemoAuthorization>());
        b.Services.AddScoped<DemoPrincipalAccessor>();
        b.Services.AddScoped<ITrustedPrincipalAccessor>(s => s.GetRequiredService<DemoPrincipalAccessor>());
        b.Services.AddSingleton(s => new ConfigurationTarget(Path.Combine(directory, "configuration.db"), s.GetRequiredService<TimeProvider>()));
        b.Services.AddTransient<ConfigurationValidator>();
        b.Services.AddTransient<ConfigurationFacts>();
        b.Services.AddTransient<AllowedConfigurationPolicy>();
        b.Services.AddTransient<ProductionApprovalPolicy>();
        b.Services.AddTransient<ConfigurationExecutor>();
        b.Services.AddTransient<ConfigurationVerifier>();
        b.Services.AddTransient<ConfigurationReconciler>();
        b.Services.AddGovernance(g => Configure(g, modelVersion), o => o.PolicyTimeout = TimeSpan.FromMilliseconds(200));
        if (store is null)
        {
            b.Services.AddGovernanceSqlite(Path.Combine(directory, "governance.db"));
        }
        else
        {
            b.Services.AddSingleton(store);
        }

        return b.Build();
    }
    public static void Configure(GovernanceBuilder b, string version = "configuration-demo/1")
    {
        b.ModelVersion(version).Action<UpdateConfigurationValue>("configuration.update", 1)
            .ValidateWith<ConfigurationValidator>().FactsWith<ConfigurationFacts>().RequireCapability("configuration.propose")
            .UsePolicy<AllowedConfigurationPolicy>("allowed-keys", "1")
            .UsePolicy<ProductionApprovalPolicy>("production-approval", "1", mayRequireApproval: true)
            .Approval("configuration.approve", TimeSpan.FromMinutes(30))
            .ExecuteWith<ConfigurationExecutor>("1").VerifyWith<ConfigurationVerifier>().ReconcileWith<ConfigurationReconciler>();
    }
    public static async Task StartAsync(IHost host)
    {
        await host.Services.GetRequiredService<ConfigurationTarget>().InitializeAsync();
        await host.StartAsync();
    }
    public static async Task StopAsync(IHost host)
    {
        await host.StopAsync();
        if (host is IAsyncDisposable a)
        {
            await a.DisposeAsync();
        }
        else
        {
            host.Dispose();
        }
    }
    public static async Task<T> As<T>(IHost host, string actor, Func<GovernanceContext, Task<T>> command, string tenant = "tenant-a", string? behalf = null)
    {
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DemoPrincipalAccessor>().Current = new(tenant, actor, actor is "alice" or "bob" or "mallory", behalf);
        return await command(scope.ServiceProvider.GetRequiredService<GovernanceContext>());
    }
}
