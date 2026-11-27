# Batch 47 — Safety Baseline and Batch 46 Gate

Classification legend: VERIFIED | IMPLEMENTED | FIXED | PROPOSED | DECISION REQUIRED | EXTERNAL | UNSUPPORTED | ASSUMPTION

## 1. Repository state (gate entry)

- VERIFIED — Repo path: `C:\Users\sydev01\.local\share\opencode\worktree\897258\proud-wolf` (`git rev-parse --show-toplevel`).
- VERIFIED — HEAD: `bacb4101e6c1c6be71565ce8061b77a6f08` (`bacb410 Phase 76+: slim release migration list`, detached HEAD, `master` tip).
- VERIFIED — Working tree at gate entry: clean (`git status`: `nothing to commit, working tree clean`; `git diff` and `git diff --cached` empty).
- VERIFIED — No destructive Git operation performed. No reset/clean/checkout/restore/stash/rebase/branch-switch. No commit. No push. No file deletions (Batch 20–46 files preserved by inspection of `src/`, `docs/`, `frontend/src`).
- VERIFIED — Appearance/Login, themes, localization, prior UI untouched at entry: `frontend/src/i18n/strings.ts` (fa/en/ar/de dictionary), `frontend/src/theme`, login pages present; no Batch 47 frontend edits at baseline time.

## 2. Batch 46 final report

- UNSUPPORTED — No `docs/ai/` tree existed at gate entry. No `docs/automation/` tree. No file matching `*batch-46*` / `*automation*` under `docs/` (`Get-ChildItem docs -Recurse -Filter *batch*` empty). There is therefore no Batch 46 final report to build on in-repo.
- ASSUMPTION — Mission statement "Batch 46 established or reviewed the automation foundation" cannot be confirmed from the repository. This baseline treats all Batch 46 automation claims as UNCONFIRMED until a report is supplied.

## 3. Automation triggers / rules / actions / execution semantics

Searched `src/**/*.cs` for `Automation|Automaton|RuleEngine|Trigger` (case variants):

- UNSUPPORTED — No automation trigger catalog exists. No rule-condition types. No allowlisted-action catalog. No rule-execution service. No simulation/preview/approval flow.
- VERIFIED — Closest existing primitives that an automation engine *could* reuse (but are not an automation engine):
  - `src/DentalLab.Application/Queue/IJobQueue.cs:8-24` — `JobRequest(JobType,PayloadJson,TenantId,IdempotencyKey,NotBeforeUtc)`, `IJobQueue.EnqueueAsync`, `IJobHandler{JobType, ExecuteAsync}`.
  - `src/DentalLab.Infrastructure/Processing/JobRunner.cs:18-48,51-154` — enqueue dedupe by `(TenantId,IdempotencyKey)`; poll 5s/batch 50; optimistic claim `State=Running`; `Count==1` handler required; at-least-once (`MUST be idempotent`); exp backoff `min(5*2^attempts, MaxDelay)`, `MaxAttempts=10` then `DeadLetter`.
  - `src/DentalLab.Application/Outbox/IOutboxWriter.cs:9-16`, `src/DentalLab.Infrastructure/Outbox/OutboxWriter.cs:13-54`, `OutboxRelay.cs:19-139` — same-UoW enqueue, `EventId` UQ idempotency, multi-handler dispatch, unknown type/handler → visible dead-letter, never silent.
  - `src/DentalLab.Application/Events/IntegrationEvents.cs:8-39` — only production event is `audit.recorded` (`Audit.cs:9-23`); `PingEvent/BoomEvent` are test-only.
- UNSUPPORTED — No event-to-rule binding. No condition evaluator. No action executor. No `automation.*` permission enforcement in services (strings exist in catalog only — see §6).

Consequence: Batch 47 MUST NOT claim to "reuse Batch 46 automation". There is no automation engine to reuse. `ai-assisted-automation-design.md` is scoped as advisory-only against an explicit empty catalog.

## 4. Event contracts / Outbox integration

- VERIFIED — Contract: `IIntegrationEvent{EventId,EventName,Version,TenantId,CorrelationId,OccurredAtUtc}` + `IIntegrationEventHandler<T>.HandleAsync` (`IntegrationEvents.cs:8-39`); guard requires non-null `EventId/EventName/CorrelationId`, `TenantId` required except pre-org `AuditRecorded`.
- VERIFIED — Outbox row: `OutboxMessage{EventId(UQ),EventName,Version,ClrType,TenantId,CorrelationId,PayloadJson,DispatchedAt,NextAttempt,DispatchAttempts,IsDeadLetter}` (`Entities/OutboxMessage.cs:7-23`); `platform.OutboxMessages` + `IX_Outbox_Pending` (`OperationsConfigurations.cs:10-25`).
- VERIFIED — Tests: `tests/DentalLab.IntegrationTests/OutboxTests.cs:16-132` (idempotent, exactly-once skip-dispatched, unroutable dead-letter, retry-then-dead-letter); `JobTests.cs:24-125` (idempotent, once-only, flaky-retry, dead-letter).

## 5. Tenant isolation

- VERIFIED — `ITenantScope{CurrentTenantId, BeginScope}` (`Application/Tenancy/ITenantScope.cs:7-10`); `AsyncLocalTenantScope` (`Infrastructure/Tenancy/AsyncLocalTenantScope.cs:9-17`); singleton (`DependencyInjection.cs:70`).
- VERIFIED — `MembershipScopeMiddleware.cs:25-89` resolves trusted context per request from claims + fresh DB (`Membership`+`Organization`, `Archived` reject, `Status==Active`, `TokenVersion` check, perms + `DentistPortalScope`), builds `MembershipContext`, `using(scope.BeginScope(OrgId))`. Memberless tokens only on `[AllowMemberless]` endpoints.
- VERIFIED — `Organization` IS tenant (`Domain/Organization/Organization.cs:1-22`); fail-closed `HasQueryFilter(e=>e.OrgId==_tenantScope.CurrentTenantId)` on ~30 roots (`OperationsDbContext.cs:112-170`). Workers bypass via `IgnoreQueryFilters` only for allowlisted system reads and pass `job.TenantId` explicitly.
- VERIFIED — Client-supplied org/clinic IDs never override trusted context: endpoint pattern `if (ctx.OrgId != orgId) return Forbidden` (e.g. `OpsEndpoints.cs`); portal scope re-checked per request from store (`MembershipScopeMiddleware.cs:75-83`); `PortalService` forces server-side `clinicId` + blind 404.

## 6. Automation / AI permissions

- VERIFIED — Permission strings reserved but unenforced: `PermissionCatalog.cs:9-40` contains `automation.read/manage/disable/approve-gate/export` and `ai.read/execute/approve-actions`; `IsKnown()` gate + `RoleService` rejects unknown strings (`RoleService.cs:26,45`); portal ceiling `{portal.read,portal.orders.create}` (`:49-52`).
- VERIFIED — Grep `ctx.Has("ai.` / `RequireAuthorization("perm:ai` / `ctx.Has("automation.` in `src/` returns zero hits at baseline. No service enforces AI or automation permissions yet. Batch 47 implements server-side enforcement for `ai.read` / `ai.execute` (see `ai-architecture.md`, `permission-aware-context-design.md`).
- VERIFIED — Endpoint enforcement pattern to reuse: `.RequireAuthorization("perm:<name>")` + service-level `if(!ctx.Has("<name>")) return Forbidden` (e.g. `FinanceEndpoints.cs:39`, `FinanceService.cs:262`).

## 7. Existing AI interfaces / dependencies / external provider config

- VERIFIED — Zero hits for `\bAI\b|AICopilot|AiAssist|OpenAI|Anthropic|LLM|Embedding` as functional code in `src/` (only EF `HasAnnotation` noise + `DataAnnotations`). No `IAiProvider`, no prompt templates, no token usage, no model config.
- VERIFIED — No external provider configuration: `appsettings.json` contains only `ConnectionStrings`, `FileStorage`, `Outbox`, `Jobs`, `Health`, `Jwt`, `Membership`, `Otp`, `Serilog`. No `Ai`/`OpenAI`/`Anthropic` section. No SDK packages for AI providers in `Directory.Packages.props` (inspection: central management, no AI SDK).
- VERIFIED — `HttpClient` / arbitrary URL fetch for AI does not exist; model must not receive unrestricted app-service access (enforced by new architecture — see `ai-threat-model.md`).
- DECISION REQUIRED — No AI provider is approved. No sandbox, no API keys, no DPA, no retention policy, no regional processing agreement. Batch 47 therefore implements provider-independent contracts + a local deterministic provider only. Any external LLM connection requires separate Product/legal approval (see `ai-provider-assessment.md`, `decisions-required.md`).

## 8. Effective database connections (read-only verification)

- VERIFIED — `sqlcmd -S localhost -E -Q "SELECT @@SERVERNAME"` returns `SAZMANYAR-DEV01`; databases `DentalLabOs_Dev` and `DentalLabOs_Test` both exist.
- VERIFIED — `src/DentalLab.Api/appsettings.json` default connection targets `DentalLabOs_Dev` (dev only). Batch 47 performs NO writes to Dev.
- VERIFIED — Test harness targets `DentalLabOs_Test` (`TestInfrastructure.cs: TestConnectionString` = env `DentalLab_TestConnection` else `Server=localhost;Database=DentalLabOs_Test;...`); schema reset covers `platform,identity,org,audit,crm,catalog,cases,files,studio,billing,inventory,dispatch,procurement,import` via Respawn; migrations applied via `db.Database.MigrateAsync()` on the Test DB only.
- IMPLEMENTED (policy) — Developer DB (`DentalLabOs_Dev`) read-only and untouched: no migration, no seed, no test run targets it. All Batch 47 DB verification runs against `DentalLabOs_Test` (isolated). Confirmation repeated in `test-evidence.md` and `final-report.md`.

## 9. Sensitive-data baseline pointer

Full classification in `ai-data-protection.md`. Summary at gate:

- VERIFIED — `Case.PatientRef` is opaque 1–100 chars, never parsed clinically (`Case.cs:42`, `CaseService.cs:79-81`); header comment: no diagnosis/national-ID fields in case contract. Treat as pseudonymous PHI.
- VERIFIED — Contact PII exists in `Clinic/Dentist{Email,Phone,Address}`, `Supplier{ContactName,Email,Phone,Address}`, `Invitation{Email}`; app-user email in Identity store. `IranianNationalCode/Mobile` are format/checksum utilities only, not identity binding.
- VERIFIED — No `Patient/Diagnosis/G-code/MachineJob` tables; `Equipment` has no CAM/job dispatch; `Finance` is lab A/R, not SaaS billing; SaaS subscription/entitlement does not exist (permission strings only).

## 10. Gate outcome

- Batch 46 automation foundation: NOT FOUND (UNSUPPORTED). Batch 47 proceeds on actual primitives (JobQueue, Outbox, Audit, tenant isolation, permission catalog) without creating a duplicate automation engine and without assuming rule/trigger catalogs.
- Existing AI foundations: NONE (VERIFIED ABSENT). Batch 47 creates the first provider-independent AI assistance layer with local-only execution.
- External provider: NONE APPROVED (DECISION REQUIRED). No credentials in source. No patient data leaves the boundary.
- Policy: Dev DB untouched; isolated Test DB only; no commit/push; no destructive Git; no file deletions; prior batches preserved.
