using Governance.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Exceptions;
using Governance.ConfigurationDemo;
using Governance.ConfigurationDemo.Domain;
using Microsoft.Extensions.DependencyInjection;

if (args.FirstOrDefault() == "--hold-lock")
{
    var locked = DemoHost.Create(args[1]);
    await DemoHost.StartAsync(locked);
    Console.WriteLine("LOCK_READY");
    await Task.Delay(Timeout.Infinite);
    return;
}
var directory = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine("demo-data", DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
Console.WriteLine("Local demo authentication simulation: Alice, Bob and worker are fixed host identities.");
Console.WriteLine("Data: " + directory);
var fault = new DemoCrash();
var host = DemoHost.Create(directory, faults: fault);
await DemoHost.StartAsync(host);
var time = host.Services.GetRequiredService<TimeProvider>();
var target = host.Services.GetRequiredService<ConfigurationTarget>();
async Task<GovernanceResult> Submit(string env, string key, string value, long version, string idem) => await DemoHost.As(host, "alice", g => g.SubmitAsync(new UpdateConfigurationValue(env, key, value, version), new(idem, time.GetUtcNow().AddHours(1))));
void Show(string label, GovernanceResult r) => Console.WriteLine($"{label}: {r.Code}; {r.Action?.State}; {r.ActionId}");
try
{
    var devVersion = (await target.ReadAsync("tenant-a", "development", "feature.new-search"))!.Version;
    var dev = await Submit("development", "feature.new-search", "true", devVersion, Guid.NewGuid().ToString());
    Show("Development submit", dev);
    Show("Development execution", await DemoHost.As(host, "worker", g => g.ExecuteAsync(dev.ActionId!.Value)));
    var productionVersion = (await target.ReadAsync("tenant-a", "production", "feature.new-search"))!.Version;
    var prod = await Submit("production", "feature.new-search", "true", productionVersion, Guid.NewGuid().ToString());
    Show("Production submit", prod);
    Show("Without approval", await DemoHost.As(host, "worker", g => g.ExecuteAsync(prod.ActionId!.Value)));
    var current = await DemoHost.As(host, "alice", g => g.GetAsync(prod.ActionId!.Value));
    Show("Alice self approval", await DemoHost.As(host, "alice", g => g.ApproveAsync(current.Action!.ApprovalId!.Value, current.Action.Revision, "reviewed")));
    Show("Bob approval", await DemoHost.As(host, "bob", g => g.ApproveAsync(current.Action!.ApprovalId!.Value, current.Action.Revision, "reviewed")));
    Show("Production execution", await DemoHost.As(host, "worker", g => g.ExecuteAsync(prod.ActionId!.Value)));
    var history = await DemoHost.As(host, "alice", g => g.GetHistoryAsync(prod.ActionId!.Value));
    foreach (var e in history.Events)
    {
        Console.WriteLine($"  {e.Sequence}: {e.Type} / {e.Code}");
    }

    Show("Forbidden key", await Submit("production", "auth.secret", "blocked", 1, Guid.NewGuid().ToString()));
    var key = Guid.NewGuid().ToString();
    var options = new SubmissionOptions(key, time.GetUtcNow().AddHours(1));
    var payload = new UpdateConfigurationValue("development", "limits.max-items", "20", (await target.ReadAsync("tenant-a", "development", "limits.max-items"))!.Version);
    var replay1 = await DemoHost.As(host, "alice", g => g.SubmitAsync(payload, options));
    var replay2 = await DemoHost.As(host, "alice", g => g.SubmitAsync(payload, options));
    Console.WriteLine("Idempotent replay same ID: " + (replay1.ActionId == replay2.ActionId));
    var stale = await Submit("development", "feature.new-search", "false", devVersion, Guid.NewGuid().ToString());
    Show("Stale version", await DemoHost.As(host, "worker", g => g.ExecuteAsync(stale.ActionId!.Value)));
    fault.Armed = true;
    try
    {
        await DemoHost.As(host, "worker", g => g.ExecuteAsync(replay1.ActionId!.Value));
    }
    catch (SimulatedCrashException) { Console.WriteLine("Simulated crash after target commit; restart follows."); }
    await DemoHost.StopAsync(host);
    host = DemoHost.Create(directory);
    await DemoHost.StartAsync(host);
    Show("Recovered", await DemoHost.As(host, "alice", g => g.GetAsync(replay1.ActionId!.Value)));
    var revoke = await Submit("development", "feature.new-search", "false", devVersion + 1, Guid.NewGuid().ToString());
    host.Services.GetRequiredService<DemoAuthorization>().Revoke("alice", "configuration.propose");
    Show("Revoked proposer", await DemoHost.As(host, "worker", g => g.ExecuteAsync(revoke.ActionId!.Value)));
}
finally { await DemoHost.StopAsync(host); }
