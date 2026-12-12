using Governance.Abstractions;
using Governance.Abstractions.Contracts;

namespace Governance.ConfigurationDemo.Domain;

public static class ConfigurationReasonCodes
{
    public static readonly ReasonCode Applied = new("Applied");
    public static readonly ReasonCode ReceiptFound = new("ReceiptFound");
    public static readonly ReasonCode ReceiptIntegrityConflict = new("ReceiptIntegrityConflict");
    public static readonly ReasonCode TargetAdvanced = new("TargetAdvanced");
    public static readonly ReasonCode EvidenceMissing = new("EvidenceMissing");
    public static readonly ReasonCode Verified = new("Verified");
    public static readonly ReasonCode KeyNotAllowed = new("KeyNotAllowed");
    public static readonly ReasonCode KeyAllowed = new("KeyAllowed");
    public static readonly ReasonCode HumanReviewRequired = new("HumanReviewRequired");
    public static readonly ReasonCode DevelopmentAllowed = new("DevelopmentAllowed");
}
