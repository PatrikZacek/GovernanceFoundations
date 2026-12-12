using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using PriceDesk.Governed.Security;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Execution;

public sealed class PriceExecutor(CatalogStore catalog, DeskPrincipal principal) : IActionExecutor<PriceChange>
{
    public async Task<ExecutionResult> ExecuteAsync(ExecutionContext<PriceChange> context, CancellationToken cancellationToken)
    {
        var result = await catalog.ApplyAsync(context.Payload, context.ExecutionKey, context.PayloadFingerprint,
            principal.Current.PrincipalId, cancellationToken);
        return result.Status switch
        {
            PriceWriteStatus.Applied => new ExecutionResult(Effect.Applied, new ReasonCode("prices.applied"), context.ExecutionKey),
            PriceWriteStatus.VersionConflict => new ExecutionResult(Effect.NotApplied, RuntimeReasonCode.TargetVersionConflict),
            _ => new ExecutionResult(Effect.NotApplied, new ReasonCode("prices." + result.Status))
        };
    }
}
