using System.Collections.Immutable;
using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationFacts(ConfigurationTarget target) : IActionFactsProvider<UpdateConfigurationValue>
{
    public async ValueTask<FactsSnapshot> ReadAsync(UpdateConfigurationValue p, TrustedPrincipal principal, CancellationToken ct)
    {
        var entry = await target.ReadAsync(principal.TenantId, p.Environment, p.Key, ct);
        return new(entry?.Version.ToString() ?? "missing", ImmutableDictionary<string, string>.Empty.Add("targetVersion", entry?.Version.ToString() ?? "missing"));
    }
}
