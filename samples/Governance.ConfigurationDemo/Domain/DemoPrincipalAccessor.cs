using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;

namespace Governance.ConfigurationDemo.Domain;

public sealed class DemoPrincipalAccessor : ITrustedPrincipalAccessor
{
    public TrustedPrincipal Current { get; set; } = new("tenant-a", "worker", false);
}
