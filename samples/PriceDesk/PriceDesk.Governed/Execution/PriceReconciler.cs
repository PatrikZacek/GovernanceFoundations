using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Execution;

public sealed class PriceReconciler(CatalogStore catalog) : IActionReconciler<PriceChange>
{
    public async Task<ExecutionResult> ReconcileAsync(ExecutionContext<PriceChange> context, CancellationToken cancellationToken)
    {
        var receipt = await catalog.ReceiptAsync(context.ExecutionKey, cancellationToken);
        return receipt is not null && receipt.Matches(context.Payload, context.PayloadFingerprint)
            ? new ExecutionResult(Effect.Applied, new ReasonCode("prices.receipt-recovered"), receipt.OperationId)
            : new ExecutionResult(Effect.Unknown, RuntimeReasonCode.ExecutionOutcomeUnknown);
    }
}
