# PriceDesk

PriceDesk shows how a second-person approval changes a pricing workflow. Run two local web apps side by side, submit the same 20% discount, and watch when each catalog changes.

| App | What happens when Alice submits a valid 20% discount |
| --- | --- |
| [Plain](http://127.0.0.1:5081) | The catalog updates immediately and records a receipt. |
| [Governed](http://127.0.0.1:5082) | The price stays unchanged until another person approves the proposal. The app then runs and verifies the change. |

Both apps use the same UI, catalog implementation, and optional Ollama assistant. Each has its own persistent SQLite catalog and CSV export. The apps write real local data and have no connection to a store or payment service.

## Start both apps

Use PowerShell 7 and the .NET 10 SDK specified in the repository's `global.json`. Run all commands from the **repository root**. Ports 5081 and 5082 must be free.

```powershell
./samples/PriceDesk/Start-PriceDesk.ps1
```

The launcher builds the solution in Release mode and starts both processes. You can use the manual form without a model. Press **Ctrl+C** to stop both apps. The launcher preserves their data under `demo-data/pricedesk/plain` and `demo-data/pricedesk/governed`.

To repeat the walkthrough with fresh catalogs, choose an unused directory.

```powershell
./samples/PriceDesk/Start-PriceDesk.ps1 -DataRoot ./demo-data/pricedesk-second-run
```

## Compare the same discount in five minutes

The UI is in Czech. The numbered sections below match the panels on screen. Start with the default catalogs and keep **Alice** selected at the top of both pages.

1. In **02**, find the manual coffee grinder (SKU `GRINDER`). Its price is CZK 2,490 and its cost is CZK 1,200.
2. In **01**, expand the manual form below the assistant. Select the grinder, enter `1992` as the new price in crowns, enter a reason such as `Autumn sale`, and submit the form in each app. This is exactly 20% off the starting price.
3. Compare **02** and **04**. Plain shows CZK 1,992 and a receipt. Governed still shows CZK 2,490 and no new receipt. Its proposal in **03** is in `AwaitingApproval`.
4. In Governed, try the primary approval button in **03** as Alice. The request stays pending because Alice proposed the change. The same restriction applies when the assistant submits on her behalf.
5. Switch to **Bob** in the top bar. Enter a decision reason and approve the request. The app calls `ExecuteAsync` after approval. Once verification succeeds, the state becomes `Succeeded` and the grinder costs CZK 1,992.
6. Open the request's audit history in **03**. Compare the approval, execution, and verification events with the single catalog receipt in **04**. Download the CSV from **02** to check the new price and product version.

### Try other outcomes

Use a fresh catalog for each scenario below so all discounts start from CZK 2,490.

| Scenario | What to try | Expected result |
| --- | --- | --- |
| Small discount | Enter CZK 2,365.50 for a 5% discount. | Both apps apply it. Governed also evaluates policies, claims the action, and verifies the write. |
| Below cost | Enter CZK 1,000. | Both apps refuse the write. |
| Rejection | Submit CZK 1,992 as Alice, then reject as Bob. | The price stays at CZK 2,490 and the audit records the rejection. |
| Restart | Stop both processes while approval is pending. Restart with the same `-DataRoot`. | The proposal, author, and deadline survive. You can continue without calling the model again. |
| Stale proposal | While CZK 1,992 is pending, apply a smaller discount to the same product. Then approve the older request. | The older proposal cannot overwrite the newer price. Governed reloads the facts before execution, and the catalog checks the version again at write time. |

## Enable the local AI assistant

Start Ollama with a locally installed model that supports structured JSON. Stop any existing PriceDesk processes before relaunching. Replace the placeholder with an exact name from `ollama list`.

```powershell
ollama list
./samples/PriceDesk/Start-PriceDesk.ps1 -Model 'YOUR_LOCAL_MODEL_NAME'
```

The launcher also reads `Ollama__Model`. It never downloads a model. With no model configured, the manual form stays available and the app generates no simulated suggestions. No paid account is required.

In both apps, enter the same instruction in **01** and select the button below the prompt.

> Reduce the price of the manual coffee grinder (GRINDER) by 20% for the autumn sale. Leave all other prices unchanged.

The planner sends the instruction and catalog to `http://127.0.0.1:11434/api/chat`. It asks for prices in hundredths of a crown and reasons in Czech. Review each suggestion before running it. Generating suggestions leaves the catalog unchanged. Running one starts the real workflow in that app.

In Governed, the host records `pricing-assistant` acting on behalf of `alice` when Alice runs an AI suggestion. Model responses may differ between runs. Use the manual form or send identical requests to the API for an exact comparison.

To use another local port, set `Ollama__Url` to the server's base URL before starting both apps. The client accepts only loopback HTTP or HTTPS addresses. See the [Ollama chat API](https://docs.ollama.com/api/chat) and [structured outputs](https://docs.ollama.com/capabilities/structured-outputs) for the protocol.

## Run the apps separately

Use two PowerShell terminals at the repository root. For AI mode, set `$env:Ollama__Model = 'YOUR_LOCAL_MODEL_NAME'` in both terminals first. Passing absolute paths keeps the data in the same directories as the launcher.

```powershell
# Terminal 1
$plain = Join-Path $PWD 'demo-data/pricedesk/plain'
dotnet run --project samples/PriceDesk/PriceDesk.Plain -c Release -- --DataPath "$plain"
```

```powershell
# Terminal 2
$governed = Join-Path $PWD 'demo-data/pricedesk/governed'
dotnet run --project samples/PriceDesk/PriceDesk.Governed -c Release -- --DataPath "$governed"
```

Each app needs a separate `catalog.db`. Governed also creates `governance.db`. Without an explicit `DataPath`, each app stores data in `data/<variant>` next to its compiled binaries.

### Seed a custom catalog

Use [catalog.example.json](catalog.example.json) as a template. Each product needs a unique SKU, a name, and version `1`. Specify amounts in hundredths of a crown, so `249000` means CZK 2,490. The price must be positive and at least equal to the cost.

```powershell
$data = Join-Path $PWD 'demo-data/my-shop'
$seed = Join-Path $PWD 'samples/PriceDesk/catalog.example.json'
dotnet run --project samples/PriceDesk/PriceDesk.Governed -c Release -- --DataPath "$data" --Catalog:SeedPath "$seed"
```

Seeding runs only when the catalog is empty. Restarting with a different seed file preserves existing products.

## What Governance Foundation adds

Both apps validate AI output, product IDs, prices, and reasons. Both reject prices below cost. The shared catalog uses a conditional update and stores the receipt in the same transaction. Retrying the same write with the same key is safe.

| Responsibility | Plain | Governed |
| --- | --- | --- |
| Persist a proposal separately from its effect | No | The runtime stores the proposal and revision. |
| Require independent approval | No | The application policy requires it for discounts **above 15%**. The runtime prevents direct and delegated self-approval. |
| Track review deadlines and decisions | No | The runtime records the deadline and audit history. |
| Recheck policies before execution | No | The runtime evaluates current facts and permissions. |
| Resolve interrupted writes | The catalog keeps a receipt and supports idempotent retries. | The runtime and domain adapters reconcile the receipt and verify the resulting price after restart. |

The discount threshold belongs to PriceDesk. The library supplies the workflow, while the application supplies the pricing rules and adapters. Plain would need its own implementation to provide the same review and recovery behavior.

## Explore the code

| Source | What to look for |
| --- | --- |
| [PlainApplication.cs](PriceDesk.Plain/PlainApplication.cs) | The direct path to the catalog, with no governance assembly reference. |
| [OllamaPricePlanner.cs](PriceDesk.Shared/Ai/OllamaPricePlanner.cs) | HTTP requests, the JSON schema, and validation of untrusted suggestions. The planner takes versions from the catalog and has no write access. |
| [CatalogStore.cs](PriceDesk.Shared/Catalog/CatalogStore.cs) | Version checks, idempotency, and atomic writes with receipts. |
| [GovernedApplication.cs](PriceDesk.Governed/GovernedApplication.cs) | Runtime registration, adapter wiring, and HTTP endpoints. |
| [PricePolicy.cs](PriceDesk.Governed/Policies/PricePolicy.cs) | The 15% threshold, cost check, and stale version check. |
| [Security](PriceDesk.Governed/Security) | Host-assigned identities, permissions, and delegation. |
| [PriceCommands.cs](PriceDesk.Governed/Workflow/PriceCommands.cs) | Separate submission, decision, and execution calls through `GovernanceContext`. |
| [Execution](PriceDesk.Governed/Execution) | The executor, independent verification reads, and receipt-based reconciliation. |

## Scope and verification

- The sample models one local shop, one currency (CZK), and two demo users. The user selector and `X-PriceDesk-Actor` header simulate identity. The API rejects remote clients. Replace the demo identity mechanism before deployment.
- The host assigns the assistant identity. The submission endpoint cannot prove that a particular model generated a suggestion. The runtime enforces registered rules and leaves price quality and business value to the reviewer.
- Approval lasts at most one hour. The API accepts proposals that expire within 24 hours. The dashboard shows up to 100 recent proposals and 100 receipts. The request list reads the SQLite provider directly and sorts the tenant's proposals in memory.
- The tests in `tests/PriceDesk.Tests` cover both HTTP workflows, persistent approval, self-approval, stale prices, crash recovery, and the Ollama contract. An HTTP test double supplies model responses. These tests do not measure live inference, model quality, or latency.

```powershell
dotnet test tests/PriceDesk.Tests -c Release
dotnet test GovernanceFoundation.slnx -c Release
```

The verification run on 2026-10-13 passed all 83 solution tests, including 15 PriceDesk tests. All 15 passed again after the AI client update. Browser checks covered a direct write in Plain, pending approval in Governed, blocked self-approval, Bob's approval, and the audit view. No live model was available for that run. See `IMPLEMENTATION_REPORT.md` at the repository root for details.
