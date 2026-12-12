using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using PriceDesk.Shared.Web;

namespace PriceDesk.Governed.Security;

public sealed class DeskPrincipal : ITrustedPrincipalAccessor
{
    public const string Assistant = "pricing-assistant";
    public TrustedPrincipal Current { get; set; } = new(DeskIdentity.Tenant, DeskIdentity.RecoveryWorker, IsHuman: false);

    public void UseHuman(string actor) => Current = new TrustedPrincipal(DeskIdentity.Tenant, actor);

    public void UseAssistant(string actor) => Current = new TrustedPrincipal(
        DeskIdentity.Tenant, Assistant, IsHuman: false, OnBehalfOfPrincipalId: actor, AgentId: "pricedesk-pricing-agent-v1");
}
