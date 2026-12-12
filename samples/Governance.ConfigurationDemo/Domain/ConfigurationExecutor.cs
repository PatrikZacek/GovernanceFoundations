using Governance.Abstractions;
using Governance.Abstractions.Abstractions;
using Governance.Abstractions.Contracts;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationExecutor(ConfigurationTarget target, DemoBehavior behavior) : IActionExecutor<UpdateConfigurationValue>
{
    public async Task<ExecutionResult> ExecuteAsync(ExecutionContext<UpdateConfigurationValue> c, CancellationToken ct)
    {
        Interlocked.Increment(ref behavior.DispatchCount);
        if (behavior.BeforeWrite is not null)
        {
            await behavior.BeforeWrite();
        }

        if (behavior.UnknownExecution)
        {
            throw new TimeoutException("SECRET_CANARY_NEVER_LOG");
        }

        return await target.ApplyAsync(c, ct);
    }
}
