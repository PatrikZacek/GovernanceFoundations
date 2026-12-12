namespace Governance.ConfigurationDemo.Domain;

public sealed record UpdateConfigurationValue(string Environment, string Key, string NewValue, long ExpectedVersion);
