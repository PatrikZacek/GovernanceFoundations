using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationVerifier(ConfigurationTarget target, DemoBehavior behavior) : IActionVerifier<UpdateConfigurationValue>
{
    public async Task<VerificationResult> VerifyAsync(ExecutionContext<UpdateConfigurationValue> c, CancellationToken ct)
    {
        Interlocked.Increment(ref behavior.VerificationCount);
        if (behavior.VerificationMismatch)
        {
            return new(VerificationOutcome.Mismatch, RuntimeReasonCode.VerificationMismatch);
        }

        var receipt = await target.ReceiptAsync(c.TenantId, c.ExecutionKey, ct);
        var entry = await target.ReadAsync(c.TenantId, c.Payload.Environment, c.Payload.Key, ct);
        if (receipt is null || entry is null)
        {
            return new(VerificationOutcome.Inconclusive, ConfigurationReasonCodes.EvidenceMissing);
        }

        if (receipt.Fingerprint != c.PayloadFingerprint || receipt.Environment != c.Payload.Environment || receipt.Key != c.Payload.Key
|| receipt.PreviousVersion != c.ExpectedVersion
|| receipt.Value != c.Payload.NewValue)
        {
            return new(VerificationOutcome.Mismatch, ConfigurationReasonCodes.ReceiptIntegrityConflict);
        }

        if (entry.Version > receipt.ResultVersion)
        {
            return new(VerificationOutcome.Inconclusive, ConfigurationReasonCodes.TargetAdvanced, c.ExecutionKey, entry.Version.ToString());
        }

        if (entry.Version != receipt.ResultVersion || entry.Value != receipt.Value)
        {
            return new(VerificationOutcome.Mismatch, RuntimeReasonCode.VerificationMismatch, c.ExecutionKey, entry.Version.ToString());
        }

        return new(VerificationOutcome.Verified, ConfigurationReasonCodes.Verified, c.ExecutionKey, entry.Version.ToString());
    }
}
