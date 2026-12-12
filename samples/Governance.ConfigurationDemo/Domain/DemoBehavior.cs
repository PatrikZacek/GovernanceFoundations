namespace Governance.ConfigurationDemo.Domain;

public sealed class DemoBehavior
{
    public bool DenyAll
    {
        get; set;
    }
    public bool PolicyThrows
    {
        get; set;
    }
    public bool PolicyTimeout
    {
        get; set;
    }
    public bool RequireDevelopmentApproval
    {
        get; set;
    }
    public bool UnknownExecution
    {
        get; set;
    }
    public bool VerificationMismatch
    {
        get; set;
    }
    public Func<Task>? BeforeWrite
    {
        get; set;
    }

    public int DispatchCount;
    public int VerificationCount;
}
