using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Policy;

namespace Governance.ConfigurationDemo.Domain;

public sealed class AllowedConfigurationPolicy(DemoBehavior behavior) : IActionPolicy<UpdateConfigurationValue>
{
    public async ValueTask<PolicyResult> EvaluateAsync(PolicyContext<UpdateConfigurationValue> c, CancellationToken ct)
    {
        if (behavior.PolicyThrows)
        {
            throw new InvalidOperationException("SECRET_CANARY_NEVER_LOG");
        }

        if (behavior.PolicyTimeout)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }

        return behavior.DenyAll || c.Payload.Key is not ("feature.new-search" or "limits.max-items") ? new(PolicyDecision.Deny, ConfigurationReasonCodes.KeyNotAllowed, "Configuration key is not allowed.") : new(PolicyDecision.Allow, ConfigurationReasonCodes.KeyAllowed, "Configuration key is allowed.");
    }
}
