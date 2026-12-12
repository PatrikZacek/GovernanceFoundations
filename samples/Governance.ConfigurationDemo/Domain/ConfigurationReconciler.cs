using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationReconciler(ConfigurationTarget target) : IActionReconciler<UpdateConfigurationValue>
{
    public async Task<ExecutionResult> ReconcileAsync(ExecutionContext<UpdateConfigurationValue> c, CancellationToken ct)
    {
        var receipt = await target.ReceiptAsync(c.TenantId, c.ExecutionKey, ct);
        return receipt?.Fingerprint == c.PayloadFingerprint ? new(Effect.Applied, ConfigurationReasonCodes.ReceiptFound, c.ExecutionKey) : new(Effect.Unknown, RuntimeReasonCode.ExecutionOutcomeUnknown);
    }
}
