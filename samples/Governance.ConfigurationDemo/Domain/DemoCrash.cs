using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using Governance.Abstractions.Exceptions;

namespace Governance.ConfigurationDemo.Domain;

public sealed class DemoCrash : IGovernanceFaults
{
    public bool Armed; public void Hit(GovernanceFaultPoint point)
    {
        if (Armed && point == GovernanceFaultPoint.AfterTargetCommit)
        {
            Armed = false;
            throw new SimulatedCrashException();
        }
    }
}
