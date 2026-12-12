namespace Governance.ConfigurationDemo.Domain;

public sealed record OperationReceipt(string Fingerprint, string Environment, string Key, long PreviousVersion, long ResultVersion, string Value);
