# Phase 28 — AI Automation Builder evidence

Runtime evidence was captured against an isolated API built from this worktree
(`127.0.0.1:5311`) and the dedicated database `DentalLabOs_Test_Mp26` (M104),
with Vite on `127.0.0.1:5312`. The browser journey creates a fresh synthetic
organization through the real API (`seedOrg`), logs in through the real UI, and
then drives the actual builder, governance and runtime endpoints. No real
patient, clinic, clinician or manufacturer data is used.

## What is real in this phase

| Capability | Status | Notes |
|---|---|---|
| Trigger registry | Real | 7 typed triggers served by the API; no frontend duplicate |
| Action registry | Real | 2 allowlisted actions; both invoke existing application services |
| Persisted draft graph | Real | `automation.AutomationVersions.GraphJson`, row-version checked |
| Visual designer | Real | Pointer drag, node add/delete, typed edge add/remove, persisted reload |
| Validation | Real | Server-side DAG validation (cycle, reachability, per-type config, contract keys) |
| Simulation | Real, side-effect free | Returns planned steps only; never calls notification/task services |
| Review/approval | Real | Version-specific decision rows + audit entries |
| Publication | Real | Approved-only; published version immutable; later edits create a new draft |
| Activation | Real | Enable / pause / disable / retire; enable reconciles the schedule |
| Manual execution | Real | Uses the published version and a re-validated execution principal |
| Domain-event execution | Real | Driven by the existing `AuditRecorded` outbox event |
| Schedules | Real, persistent | DB-stored next-run, timezone-aware, DST policy in code |
| Idempotency | Real | Unique `(OrgId, IdempotencyKey)` plus pre-check |
| Safe retry | Real | Refuses replay after a completed side-effecting action or after a newer publication |
| Execution history | Real | Execution + per-node rows, tenant-scoped reads |
| Templates | Real | 4 catalogue templates → draft only, validated before use |
| Cancellation | Real, safe-boundary | Pending runs stop immediately; running runs stop before the next node |
| Branch scope | Real | Manual runs and event triggers require a matching branch |
| Loop protection | Real | Self-trigger detection at validation + chain-depth limit 3 |
| AI authoring | Deterministic only | No LLM configured. `Generative=false`, provider `deterministic-template-v1` |

## Trigger catalog (as registered)

| Key | Kind | Real source | Required permission |
|---|---|---|---|
| `manual.start` | manual | Authorized manual request | `automation.manage` |
| `case.created` | event | `AuditRecorded.Action = case.created` | `cases.read` |
| `case.accepted` | event | `AuditRecorded.Action = case.accepted` | `cases.read` |
| `quality.ncr.created` | event | `AuditRecorded.Action = quality.ncr.created` | `quality.read` |
| `document.uploaded` | event | `AuditRecorded.Action = document.uploaded` | `assets.read` |
| `schedule.daily` | schedule | Persisted `AutomationSchedules` row, polled | `automation.manage` |
| `schedule.weekly` | schedule | Persisted `AutomationSchedules` row, polled | `automation.manage` |

Event triggers are matched by aliasing the audit action to the published
version's trigger key. No additional domain events were invented and no second
event bus exists.

## Action catalog (as registered)

| Key | Risk | Idempotency | Retry | Approval | Delegates to |
|---|---:|---|---|---|---|
| `notification.send` | 1 | Dedupe key `automation:{executionId}:{nodeId}` | Allowed | Not mandatory | `NotificationService.CreateAsync` |
| `task.create` | 2 | Not idempotent | Blocked by runtime retry guard | Required | `ProductionService.CreateTaskAsync` |

No action performs arbitrary SQL, HTTP, shell, reflection or code evaluation.
The designer cannot lower a risk level; risk, permissions and approval needs are
derived from the server catalog at validation, submission and execution time.

## Architecture (files)

| Layer | Path | Responsibility |
|---|---|---|
| Domain | `src/DentalLab.Domain/Automation/Automation.cs` | Definition, versions, approvals, executions, node executions, schedules |
| Application | `src/DentalLab.Application/Automation/AutomationCatalog.cs` | Allowlisted trigger/action registry |
| Application | `AutomationGraphEngine.cs` | Serialization, DAG validation, condition operators, template resolution |
| Application | `AutomationService.cs` | Draft lifecycle, validation, simulation, deterministic authoring, comparison |
| Application | `AutomationScheduleService.cs` | Timezone/DST schedule math and persistence |
| Application | `AutomationRuntimeService.cs` | Manual/event/schedule execution, idempotency, retry guard |
| Infrastructure | `Automation/Stores/EfAutomationStore.cs` | Tenant-scoped persistence |
| Infrastructure | `Automation/AutomationAuditTriggerHandler.cs` | Bridges existing `AuditRecorded` outbox handler |
| Infrastructure | `Automation/AutomationSchedulerService.cs` | Persistent due-schedule poller (15 s) |
| Infrastructure | `Persistence/Migrations/20261108190936_M104_AutomationBuilder.cs` | Additive schema |
| API | `src/DentalLab.Api/Endpoints/AutomationEndpoints.cs` | Permission-guarded endpoints under `/api/v1/orgs/{orgId}` |
| Frontend | `frontend/src/pages/AutomationBuilder.tsx` | Overview, deterministic draft, designer, governance, monitoring |
| Frontend | `frontend/src/i18n/automationStrings.ts` | fa/en/ar/de Phase 28 copy |

Reused infrastructure: `AuditRecorded` integration event + outbox relay,
`NotificationService`, `ProductionService`, `IAuditWriter`, `IUnitOfWork`,
`IClock`, membership/organization stores, permission catalog, EF row versions.

## Automated evidence

| Command | Result |
|---|---|
| `dotnet build DentalLab.slnx --nologo -v q` | Build succeeded, 0 warnings, 0 errors |
| Unit tests | **390 passed**, 0 failed, 0 skipped |
| Architecture tests | **10 passed**, 0 failed |
| Integration suite on `DentalLabOs_Test_Mp26` | **683 passed**, 0 failed, 0 skipped |
| Phase 28 focused integration | **9 passed** (lifecycle/simulation/manual run, task action + approval, duplicate event, two event triggers, schedule run, cancellation, branch scope, templates, tenant isolation) |
| `npx tsc --noEmit` | No errors |
| `node scripts/check-i18n.mjs` | 4,329 base keys + assistant/automation keys × 4 locales, 0 problems |
| Frontend unit tests (`vitest run src/studio`) | **27 passed** |
| Frontend production build | Success (pre-existing chunk-size warning only) |
| MP28 Playwright E2E | **1 passed**, 0 failed, 9.9 s |

## Screenshots (real runtime)

| File | Shows |
|---|---|
| `auto-overview-en.png` | Empty list, blank-create form, deterministic draft form, read-only notice |
| `auto-ai-draft-en.png` | Draft produced from a description, opened in the designer |
| `auto-simulation-en.png` | Validation result, simulation steps, "no real side effects" |
| `auto-designer-en.png` | Node library, canvas with trigger→action→end, configuration panel, governance buttons |
| `auto-execution-en.png` | Succeeded execution and node-level detail |
| `auto-templates-en.png` | Four real templates with approval marker and safety notes |
| `auto-template-use-en.png` | Draft created from a template, opened in the designer |
| `auto-mobile-en.png` | 390×844 layout |
| `auto-rtl-fa.png` | Persian RTL layout |

## Reproduction

```powershell
# API (isolated)
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:ConnectionStrings__Default='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet run --no-build --project src/DentalLab.Api --urls http://127.0.0.1:5311

# Web (separate shell)
$env:E2E_API_URL='http://127.0.0.1:5311/api/v1'
$env:E2E_WEB_PORT='5312'
npx vite --strictPort

# Evidence
$env:E2E_API_URL='http://127.0.0.1:5311/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5312'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp26'
npx playwright test e2e/mp28-evidence.spec.ts --project=desktop-1280
```

Do not run the integration suite and the E2E spec concurrently against
`DentalLabOs_Test_Mp26`: the integration fixture resets the database, which
makes the browser journey fail mid-run. Run them sequentially.

## Database

- `M104_AutomationBuilder` creates 6 additive tables in the `automation` schema:
  `AutomationDefinitions`, `AutomationVersions`, `AutomationApprovals`,
  `AutomationExecutions`, `AutomationNodeExecutions`, `AutomationSchedules`.
- `M105_AutomationCancellation` adds the nullable
  `AutomationExecutions.CancelRequestedAtUtc` column used by safe-boundary
  cancellation.
- Both applied only to `DentalLabOs_Test_Mp26` (verified: `__EFMigrationsHistory`
  top row `20261108194428_M105_AutomationCancellation`).
- `DentalLabOs_Dev` remains at `M103_UniqueEmail` and was not migrated. It
  already contained unrelated legacy `automation.AutomationRules` /
  `automation.AutomationRuns` tables created on 2026-11-02, which are not part
  of the current model and were left untouched.
- No existing table, column or row was dropped or rewritten.

## Known limitations

- **No generative AI.** There is no configured LLM in this deployment. Authoring
  is keyword/template selection over the real catalog and is labelled as such in
  API (`generativeAi=false`, `aiProvider="none"`) and UI. No model response is
  fabricated.
- **No arbitrary connectors.** Only the two registered actions exist; there is no
  HTTP node, no webhook intake, no secret management surface, and therefore no
  inbound integration trigger.
- **Cancellation is cooperative.** A `Pending` run stops immediately; a `Running`
  run stops before its next node. A node already executing (and any side effect it
  produced) is not rolled back, and the UI says so.
- **Loop protection is bounded, not omniscient.** Validation rejects a graph whose
  action emits its own trigger event (`graph.self-trigger`), and the runtime
  refuses chains deeper than 3. Cross-automation cycles that pass an event through
  an external system would still need correlation-based tracing.
- **Single-writer schedule semantics.** The scheduler advances `NextRunUtc`
  before running, which prevents the same occurrence from being claimed twice in
  practice, but there is no distributed lease/lock for multi-instance hosting.
- **Retry scope.** Retry is only offered for executions that failed before any
  action succeeded (pure nodes only), so replay is side-effect free. There is no
  checkpoint-level resume of partially completed graphs.
- **Templates are built in, not authorable.** Four built-in templates create
  drafts only; organizations cannot yet author or share their own templates.
- **Branch scope uses the caller's active branch.** A branch-scoped automation is
  executable only by a member whose active branch matches, and event triggers
  require the triggering membership to be in that branch. Owner-level
  cross-branch override is not implemented.
- **Approval is a single decision**, not a multi-step policy matrix.
