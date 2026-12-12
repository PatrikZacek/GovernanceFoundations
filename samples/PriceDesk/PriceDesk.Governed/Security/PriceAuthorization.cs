using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed.Security;

public sealed class PriceAuthorization : IGovernanceAuthorizationService
{
    public const string ProposeCapability = "prices.propose";
    public const string ApproveCapability = "prices.approve";

    public ValueTask<bool> AuthorizeAsync(AuthorizationRequest request, CancellationToken ct)
    {
        var principal = request.Principal;
        var human = principal.IsHuman && principal.PrincipalId is "alice" or "bob";
        var delegatedAgent = !principal.IsHuman && principal.PrincipalId == DeskPrincipal.Assistant
            && principal.OnBehalfOfPrincipalId is "alice" or "bob";
        if (principal.TenantId != DeskIdentity.Tenant
            || request.ResourceId != "*" && !request.ResourceId.StartsWith("product/", StringComparison.Ordinal))
        {
            return ValueTask.FromResult(false);
        }

        return ValueTask.FromResult(request.Operation switch
        {
            GovernanceOperation.Propose => request.Capability == ProposeCapability && (human || delegatedAgent),
            GovernanceOperation.Approve => request.Capability == ApproveCapability && human,
            GovernanceOperation.Execute => human || principal.PrincipalId == DeskIdentity.RecoveryWorker,
            GovernanceOperation.Read => human || principal.PrincipalId == DeskIdentity.RecoveryWorker,
            GovernanceOperation.Cancel => human && principal.PrincipalId == request.OwnerId,
            _ => false
        });
    }
}
