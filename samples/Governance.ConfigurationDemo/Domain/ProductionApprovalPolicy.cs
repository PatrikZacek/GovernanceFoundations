using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Policy;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ProductionApprovalPolicy(DemoBehavior behavior) : IActionPolicy<UpdateConfigurationValue>
{
    public ValueTask<PolicyResult> EvaluateAsync(PolicyContext<UpdateConfigurationValue> c, CancellationToken ct) => ValueTask.FromResult(c.Payload.Environment == "production" || behavior.RequireDevelopmentApproval ? new PolicyResult(PolicyDecision.RequireApproval, ConfigurationReasonCodes.HumanReviewRequired, "A human approval is required.") : new(PolicyDecision.Allow, ConfigurationReasonCodes.DevelopmentAllowed, "Development change is allowed."));
}
