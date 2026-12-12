# GovernanceFoundations

Governance Foundation is a .NET library for applications that need to review a proposed change before applying it. The runtime validates the proposal, checks permissions and policies, and requests human approval when required. The application explicitly starts execution. The runtime then verifies the result and records an audit trail.

**Submitting or approving an action never writes to the target system.** Only `ExecuteAsync` can dispatch the stored proposal to the executor. The library runs locally without an AI model or account.

## Try the samples

Use the .NET 10 SDK from `global.json` (10.0.403, with roll-forward disabled). The projects target `net10.0`. `Directory.Packages.props` sets the Hosting and EF Core package versions to 10.0.12. Run the commands below from the repository root.

### Follow a configuration change in the console

```powershell
dotnet restore samples/Governance.ConfigurationDemo --configfile NuGet.Config
dotnet run --project samples/Governance.ConfigurationDemo -c Release --no-restore
```

The [console demo](samples/Governance.ConfigurationDemo/Program.cs) changes a development setting, then asks Alice to propose a production change. Look for these results in the output.

| Step | Result | Action state |
| --- | --- | --- |
| The worker applies the development change | `Verified` | `Succeeded` |
| The worker tries to run the production change before approval | `ApprovalRequired` | `AwaitingApproval` |
| Alice tries to approve her own proposal | `SelfApprovalForbidden` | `AwaitingApproval` |
| Bob approves it | `HumanApproved` | `Ready` |
| The worker executes it | `Verified` | `Succeeded` |

The demo also rejects a forbidden key, replays a submission with the same action ID, detects a stale version, and blocks a proposer whose permissions were revoked. It simulates a crash just after the target commits. After restart, the `Recovered` line should report `Verified` and `Succeeded`.

By default, each run creates a timestamped directory under `demo-data`. To reuse the same databases across runs, pass the same absolute path each time.

```powershell
$data = Join-Path $PWD 'demo-data/my-run'
dotnet run --project samples/Governance.ConfigurationDemo -c Release --no-restore -- "$data"
```

The demo preserves existing data. The host simulates authentication with fixed identities for Alice, Bob, and the worker. Mallory belongs to another tenant. The host supplies capabilities independently of the submitted JSON.

### Compare two price changes in a browser

[PriceDesk](samples/PriceDesk/README.md) runs two local web apps with the same interface, catalog logic, and optional Ollama assistant. Try the same discount in both and see when the price changes. To start in manual mode, leave `Ollama__Model` unset and run this command in PowerShell 7.

```powershell
./samples/PriceDesk/Start-PriceDesk.ps1
```

Open [Plain](http://127.0.0.1:5081) and [Governed](http://127.0.0.1:5082). Plain applies a valid price directly. Governed requires a second person to approve discounts above 15%. The [five-minute walkthrough](samples/PriceDesk/README.md#compare-the-same-discount-in-five-minutes) also covers AI suggestions, audit history, and recovery.

## Install local packages

| Package | Purpose | Internal dependency |
| --- | --- | --- |
| Governance.Abstractions | Public contracts, policies, states and results | None |
| Governance.Core | Lifecycle, model builder and hosting | Governance.Abstractions |
| Governance.Persistence.Sqlite | Durable EF Core SQLite store and migrations | Governance.Core |

The initial package version for review is **0.1.0**. Testing utilities and fixtures are excluded. Installing `Governance.Persistence.Sqlite` brings in Core and Abstractions as dependencies. See the [MIT license](LICENSE) and [release instructions](docs/RELEASING.md) for versioning, artifact review, approval, and NuGet.org setup.

Build the packages, then replace `MyApplication.csproj` with the path to your project. Keep a feed such as NuGet.org enabled for Microsoft dependencies alongside the local feed.

```powershell
dotnet pack GovernanceFoundations.slnx -c Release -o artifacts/packages
dotnet add MyApplication.csproj package Governance.Persistence.Sqlite --version 0.1.0 --source ./artifacts/packages --no-restore
dotnet restore MyApplication.csproj --source ./artifacts/packages --source https://api.nuget.org/v3/index.json
```

These commands build packages locally without publishing to NuGet.org. The [standalone consumer](tests/PackageConsumer/Program.cs) registers a `ConsumerAction` using NuGet references alone. It stays outside the solution so the solution can build before the packages exist.

## Register an action

Start with [DemoHost.cs](samples/Governance.ConfigurationDemo/DemoHost.cs) for a complete host. The following excerpt shows how the configuration demo connects its action type to its policies and adapters.

```csharp
using Governance.ConfigurationDemo.Domain;
using Governance.Core.Hosting;
using Governance.Persistence.Sqlite.Storage;
using Microsoft.Extensions.DependencyInjection;

// Register the host services and the adapter types in DI first.
services.AddGovernance(model => model
    .ModelVersion("configuration-demo/1")
    .Action<UpdateConfigurationValue>("configuration.update", 1)
    .ValidateWith<ConfigurationValidator>()
    .FactsWith<ConfigurationFacts>()
    .RequireCapability("configuration.propose")
    .UsePolicy<AllowedConfigurationPolicy>("allowed-keys", "1")
    .UsePolicy<ProductionApprovalPolicy>("production-approval", "1", mayRequireApproval: true)
    .Approval("configuration.approve", TimeSpan.FromMinutes(30))
    .ExecuteWith<ConfigurationExecutor>("1")
    .VerifyWith<ConfigurationVerifier>()
    .ReconcileWith<ConfigurationReconciler>());

services.AddGovernanceSqlite(Path.Combine(directory, "governance.db"));
```

1. **Supply trusted identities.** Implement `ITrustedPrincipalAccessor` and `IGovernanceAuthorizationService`. Authorization checks the operation, tenant, resource, capability, and owner. A resource of `*` checks whether the caller may propose that action type. The runtime separately checks the specific target. For delegation, authorize both the service and the represented principal and verify their relationship.
2. **Register the adapters.** Provide a validator, a read-only facts provider, policies, an executor, and a verifier. A reconciler can establish what happened after an interrupted execution. Register each implementation in dependency injection. Any policy marked `mayRequireApproval: true` needs an approval capability and lifetime when the model is built.
3. **Version the model.** Choose a stable action ID, schema version, and capability. The manifest hashes the declared configuration. When implementation behavior changes, bump the relevant model, policy, or adapter version. Keep historical action types and schemas available for recovery.
4. **Start the host.** `AddGovernance` builds an immutable model and registers a scoped [GovernanceContext](src/Governance.Core/GovernanceContext.cs). Startup validates the required services, acquires the SQLite database lock, applies migrations, and runs recovery. Wait for startup to finish before issuing commands.

Use a fresh scope for each request. When a proposal needs human review, save its ID and return to the caller. A later request can load the current revision and act on it. No task, scope, or database transaction needs to stay open during the wait. Avoid sharing a context across concurrent requests.

## Work with a proposal

| Method | Behavior |
| --- | --- |
| `PreviewAsync` | Evaluates a proposal without persisting it or granting execution rights. |
| `SubmitAsync`, `SubmitJsonAsync` | Normalize and persist the proposal. JSON input rejects unknown and duplicate properties. The default UTF-8 limit is 64 KiB before and after normalization. |
| `GetAsync`, `GetHistoryAsync` | Return authorized views without payloads or internal receipts. History uses a sequence cursor and returns up to 100 events per page. |
| `ApproveAsync`, `RejectAsync` | Record the current human's decision against the expected revision. Repeating the same decision as the same actor is safe. A conflicting decision returns a conflict. |
| `ExecuteAsync` | Reloads the saved snapshot, rechecks authorization and policies, and atomically claims a ready action. Callers cannot replace the payload or bypass the checks. |
| `CancelAsync` | Cancels an action before a worker claims it, subject to a revision check. |
| `RetryEvaluationAsync` | Retries an action in `EvaluationFailed` and records a new audit transition. Requires worker authorization. |

### State transitions

| Current state | Possible next states |
| --- | --- |
| `Submitted` | `Ready`, `AwaitingApproval`, `Denied`, `EvaluationFailed`, `Expired`, `Superseded`, `Cancelled` |
| `Ready` | `Executing`, `AwaitingApproval`, `Denied`, `EvaluationFailed`, `Expired`, `Superseded`, `Cancelled`. Re-evaluation can also leave it ready. |
| `AwaitingApproval` | `Ready`, `Rejected`, `Expired`, `Superseded`, `Cancelled`. A pre-execution check can also deny the action, fail evaluation, or leave it waiting. |
| `EvaluationFailed` | `Submitted` on retry, or `Cancelled` |
| `Executing` | `Verifying`, `Failed`, `OutcomeUnknown`, or `Superseded` on a confirmed target version conflict |
| `Verifying` | `Succeeded`, `VerificationFailed`, `OutcomeUnknown` |
| `OutcomeUnknown` | `Verifying` or `Failed` when reconciliation provides evidence |
| All terminal states | No further transitions |

`Succeeded` requires a confirmed effect and successful verification. `Failed` means the target confirmed that the change did not take effect. A timeout or cancellation after dispatch leaves the outcome unknown unless there is evidence to resolve it. The runtime neither compensates automatically nor blindly repeats the write.

## SQLite storage and crash recovery

The configuration demo uses two independent databases.

- **`governance.db`** stores the lifecycle revision, append-only records, and audit events in a short transaction. Each claim identifies the exact execution attempt and its last evaluation. If the commit result is unclear, the worker must confirm that it owns that persisted attempt before dispatching.
- **`configuration.db`** stores the target setting and the operation receipt in one transaction. The [target adapter](samples/Governance.ConfigurationDemo/Domain/ConfigurationTarget.cs) checks tenant, environment, key, and expected version in the update. The execution key stays fixed for the action's lifetime. The adapter never advances a stale expected version automatically.

Startup runs recovery before workers begin processing new requests.

| Interrupted state | What happens on restart |
| --- | --- |
| `Submitted` | Evaluate the stored proposal. The default is three attempts. Set `MaxRecoveryEvaluationAttempts` from 1 to 10. Each retry records a transition and evaluation. Exhausted retries leave `EvaluationFailed` for explicit retry. |
| `Executing` | Mark the outcome unknown and seek evidence from the target. Recovery never invokes the executor again. |
| `OutcomeUnknown` | Ask the reconciler for evidence. A missing receipt alone cannot establish that the write failed. |
| `Verifying` | Repeat only the read-only verification. |

The configuration verifier checks the receipt, fingerprint, value, and resulting version. A later target change produces `Inconclusive` with `TargetAdvanced`. The verifier preserves the newer value and leaves the historical outcome unresolved.

The [SQLite provider](src/Governance.Persistence.Sqlite/Storage/RuntimeDb.cs) maps ten EF Core entities with tenant-scoped foreign keys, a revision concurrency token, and indexes for recovery. The relational migration converts earlier JSON aggregates and histories at startup. **Back up an existing database before upgrading.** No reset is required. See the [SQLite migrations](src/Governance.Persistence.Sqlite/Migrations) for the schema and upgrade steps.

## Operational limits and audit data

- Run one host process per runtime database. It can handle concurrent operations. A second host fails to start. Keep the host and store alive until operations finish, then dispose of them. Avoid filesystem aliases for the same database. Clusters, network filesystems, and distributed fencing are unsupported.
- The host, policies, and adapters run as trusted code. They can access internal interfaces. The runtime cannot isolate malicious in-process code or protect against an administrator with access to the SQLite file.
- Policies and verifiers have read-only contracts. Authors must choose safe reason codes and messages. The public audit excludes exceptions, invalid raw payloads, and free-form approval comments. Decisions use `HumanApproved` and `HumanRejected`.
- [GovernanceAuditProjection](src/Governance.Core/Runtime/GovernanceAuditProjection.cs) limits policy details to IDs, versions, decisions, safe reasons, manifest information, and the facts version. It excludes payloads, fact values, and receipts. **The runtime database stores internal payloads in plaintext.** Use only non-sensitive sample data.
- Revocation visible at the pre-execution check blocks dispatch. If permissions must also hold during an external write, enforce that condition atomically at the target.

## Typed codes and JSON compatibility

`StoreResultCode` describes the storage operation. An action can be denied even when the store successfully records the decision. `RuntimeReasonCode` identifies standard runtime reasons. `EvaluationPhase`, `AuditEventType`, and `GovernanceFaultPoint` also use enums.

```csharp
if (storeResult.Code == StoreResultCode.Ok)
{
    // The store committed the operation. The action may still be Denied.
}

if (result.Code == RuntimeReasonCode.PolicyDenied)
{
    // A policy denied the proposal.
}

var applicationReason = new ReasonCode("billing.invoice-locked");
var execution = new ExecutionResult(Effect.NotApplied, applicationReason);
```

Construct a [ReasonCode](src/Governance.Abstractions/Contracts/ReasonCode.cs) explicitly for application-specific reasons. This immutable value accepts 1–80 ASCII letters, digits, dots, hyphens, or underscores. Standard runtime and store enums convert directly. See [ConfigurationReasonCodes](samples/Governance.ConfigurationDemo/Domain/ConfigurationReasonCodes.cs) in the sample. Applications also define their own capabilities, action and policy IDs, model and policy versions, and facts keys.

Replacing string parameters with typed codes, phases, and fault points **breaks C# source compatibility**. JSON keeps the original strings, including `"Code":"Ok"`, `"Phase":"pre-execution"`, and `"Type":"Claim"`. Closed enums reject numbers and unknown values. The default `StoreResultCode.Unspecified` never indicates success.

The typed-code change alone required no database migration. The later relational SQLite change does. [TypedCodeTests](tests/Governance.UnitTests/TypedCodeTests.cs) cover the wire format. Compatibility checks also ran the new demo host against an isolated database created by the earlier assemblies.

## Project map

| Project | Responsibilities |
| --- | --- |
| [Governance.Abstractions](src/Governance.Abstractions) | Public contracts and immutable data types. No package dependencies. |
| [Governance.Core](src/Governance.Core) | Scoped context and shared state transitions. `Model` defines registrations and typed adapters, `Runtime` implements lifecycle operations, and `Hosting` handles startup and dependency injection. |
| [Governance.Persistence.Sqlite](src/Governance.Persistence.Sqlite) | `Storage` handles transactional access, `Configuration` and `Mapping` define the EF model and conversions, `Hosting` manages locks and initialization, and `Migrations` contains the schema snapshot and upgrades. |
| [Governance.Testing](src/Governance.Testing) | In-memory store, controllable clock, and fault injection for tests. |
| [Governance.ConfigurationDemo](samples/Governance.ConfigurationDemo) | Console host, configuration policies, and a SQLite target adapter. |
| [PriceDesk](samples/PriceDesk) | Two web apps that share a catalog implementation, UI, and optional AI planner. |

Core depends on the contracts and stays independent of EF Core, SQLite, ASP.NET, and model SDKs. Persistence and Testing depend on Core and share its transition rules. The sample projects are outside the package dependency graph.

## Verify the solution

The solution covers the libraries and their tests. Run the samples separately using the commands above.

```powershell
dotnet restore GovernanceFoundations.slnx --locked-mode
dotnet build GovernanceFoundations.slnx -c Release --no-restore
dotnet test GovernanceFoundations.slnx -c Release --no-build
dotnet pack GovernanceFoundations.slnx -c Release --no-build -o artifacts/packages
pwsh ./eng/Verify-Packages.ps1 -Version 0.1.0
pwsh ./eng/Smoke-Test.ps1 -Version 0.1.0
```

CI runs the same checks on Linux and Windows. The consumer smoke test copies a
standalone consumer outside the repository, restores all three packages from the
local feed using an empty package cache, and exercises hosting and SQLite recovery.
No `ProjectReference` or linked source files are used by that consumer.

Persistence tests use real SQLite. The suite injects faults at specific crash points, controls time, and runs concurrent operations with `Task.Run` and `Task.WhenAll`. A29 starts a second process to test the host lock.

The persistence design draws on the EF Core guides to [optimistic concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency), [transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions), and [applying migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).
