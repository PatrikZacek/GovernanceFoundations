using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using PriceDesk.Shared.Catalog;

namespace PriceDesk.Governed.Execution;

public sealed class PriceVerifier(CatalogStore catalog) : IActionVerifier<PriceChange>
{
    public async Task<VerificationResult> VerifyAsync(ExecutionContext<PriceChange> context, CancellationToken cancellationToken)
    {
        var receipt = await catalog.ReceiptAsync(context.ExecutionKey, cancellationToken);
        var product = await catalog.FindAsync(context.Payload.ProductId, cancellationToken);
        if (receipt is null || product is null)
        {
            return new VerificationResult(VerificationOutcome.Inconclusive, new ReasonCode("prices.evidence-missing"));
        }
        if (!receipt.Matches(context.Payload, context.PayloadFingerprint))
        {
            return new VerificationResult(VerificationOutcome.Mismatch, new ReasonCode("prices.receipt-mismatch"));
        }
        if (product.Version > receipt.ResultVersion)
        {
            return new VerificationResult(VerificationOutcome.Inconclusive, new ReasonCode("prices.target-advanced"));
        }
        return product.PriceCents == receipt.NewPriceCents && product.Version == receipt.ResultVersion
            ? new VerificationResult(VerificationOutcome.Verified, new ReasonCode("prices.verified"), receipt.OperationId, product.Version.ToString())
            : new VerificationResult(VerificationOutcome.Mismatch, RuntimeReasonCode.VerificationMismatch);
    }
}
