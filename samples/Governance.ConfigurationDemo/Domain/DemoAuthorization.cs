using System.Collections.Concurrent;
using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;

namespace Governance.ConfigurationDemo.Domain;

public sealed class DemoAuthorization : IGovernanceAuthorizationService
{
    private readonly ConcurrentDictionary<(string, string, string), bool> revocations = new();
    public void Revoke(string principal, string capability, string tenant = "tenant-a") => revocations[(tenant, principal, capability)] = true;
    public ValueTask<bool> AuthorizeAsync(AuthorizationRequest r, CancellationToken ct)
    {
        var p = r.Principal;
        if (revocations.ContainsKey((p.TenantId, p.PrincipalId, r.Capability)))
        {
            return ValueTask.FromResult(false);
        }

        if (p.TenantId != "tenant-a" || p.PrincipalId is not ("alice" or "bob" or "worker" or "service"))
        {
            return ValueTask.FromResult(false);
        }

        if (p.OnBehalfOfPrincipalId is not null && (p.PrincipalId != "service" || p.OnBehalfOfPrincipalId != "alice"))
        {
            return ValueTask.FromResult(false);
        }

        if (r.ResourceId != "*" && !r.ResourceId.StartsWith("development/", StringComparison.Ordinal)
&& !r.ResourceId.StartsWith("production/", StringComparison.Ordinal))
        {
            return ValueTask.FromResult(false);
        }

        var allowed = r.Operation switch
        {
            GovernanceOperation.Propose => r.Capability == "configuration.propose" && p.PrincipalId is "alice" or "bob" or "service",
            GovernanceOperation.Approve => r.Capability == "configuration.approve" && p.IsHuman && p.PrincipalId is "bob" or "alice",
            GovernanceOperation.Execute => r.Capability == "governance.execute" && p.PrincipalId == "worker",
            GovernanceOperation.Read => p.PrincipalId is "worker" or "bob" || p.PrincipalId == r.OwnerId,
            GovernanceOperation.Cancel => p.PrincipalId == r.OwnerId,
            _ => false
        };
        return ValueTask.FromResult(allowed);
    }
}
