# MASTER-BATCH-82-REPORT — Design-to-Production Pipeline & Traceability

## A. Execution Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Git status: 241 dirty → 250 dirty entries. Delta is Batch82 additions
  (domain, service, ports, EF config, DI, endpoints, DTOs, validators,
  M76 ×2 files + snapshot, 2 test files, Studio/CaseDetail/i18n edits,
  18 docs); zero user-work deletions (one scratch-file restore during a
  syntax bisect, byte-identical).
- Foreign `:5173` (PID 17168, calm-wolf) verified by command line before
  every action, never touched. Own servers reaped at end (Test API
  `:5199`, vite `:5190`, isolated stack `:5299/:5290`); post-reap only
  `:5173` listens.
- Databases: Dev read-only always. Test `DentalLabOs_Test` (xUnit, auto-
  migrated by `TestDatabaseSetup` incl. M76). E2E `DentalLabOs_Test_E2E`
  (migrated via approved `scripts/setup-e2e-db.ps1` — the one process gap
  found: the isolated stack does NOT migrate at boot, so M76 required the
  explicit script run). No Dev/Prod contact, no manual `database update`
  against anything else. Synthetic users only.
- Active duration: ~3.5h of executed verification + implementation (three
  parallel audits, service + migration + tests, panel + i18n, 8 backend +
  3 mocked + 2 real test runs, full gates). Not padded to 6h.

## B. Existing Architecture (audited, not assumed)

- Case lifecycle Draft→Submitted→Accepted→Completed with revise/assign/
  cancel branches; history via `CaseEvent` (the Case360 timeline source).
- Assets: predecessor-chain versioning (`SupersedesAssetId`, filtered
  unique = one successor), soft-delete, case links; bytes in
  tenant-prefixed `LocalFileStore` with sniffing.
- Review layer pins exact versions (`DesignApproval.AssetVersion`,
  revision requests) but is **disconnected from Production by design**.
- Production: Accepted-only tasks, guarded transitions, skill/dependency/
  checklist/subtask rules, RowVersion concurrency, append-only
  inspections, idempotent rework-per-Fail.
- **Gap proven**: no handoff entity existed; tasks carry no asset/version
  reference (`TaskComment.AttachmentAssetId` is display-only). Hence one
  new aggregate, nothing else.

## C. Handoff Implementation

- Domain: `DesignHandoff` (case + AssetId + snapshotted AssetVersion +
  optional TaskId + optional SupersedesHandoffId + Note≤2000 +
  Active/Superseded/Cancelled + RowVersion); filtered unique index
  (Org,Case,Asset,Version) WHERE Active = duplicate prevention at the DB.
- Preflight: 7 real checks + existing-active + latest-approval +
  open-review count; read-only, `tasks.read`; never all-green when a
  check fails; advisory by design (create re-validates everything).
- Persistence: `cases.DesignHandoffs`, EF config matches M76 exactly,
  query filter + `IgnoreQueryFilters+OrgId` stores, DI registered.
- Idempotency: the unique index IS the dedupe rule (409 on repeat);
  supersede chains are distinct rows (correct, not dups).
- Concurrency: RowVersion on cancel/supersede; unique + EF concurrency
  violations → 409 refresh-and-retry. Parallel-race test not claimed.
- Authorization: `tasks.read/create/cancel` reused; blind-404 org/case/
  asset/task/handoff checks; suspended writes 403, reads 200.
- Tests: `HandoffEndpointsTests` 8/8 (anon 401, cross-org 404 ×3 incl.
  forged cancel, draft 409, happy+duplicate 409, stale 422, forged
  asset/task 404, supersede/cancel lifecycle, suspended 403/200,
  limited-ctx Forbidden ×4).

## D. Production Integration

No parallel board. Handoffs link existing tasks (same-case,
non-terminal, verified) or wait as incoming (TaskId null, case-visible).
All task transitions untouched (full suite still 434/434). Task →
handoffs via `?taskId=`; Studio links `#task-` anchors. Newer-version
visibility is a documented data rule (no fake badge).

## E. QC and Rework

No QC changes (none needed). Traceability: inspection.TaskId → task
handoffs name exact versions; Fail → rework (`SourceInspectionId`) →
revised asset (supersedes) → superseding handoff → reinspection. The
real supersede test walks the whole loop; history rows preserve every
step.

## F. Case360 and Workbench

Case360: handoff events flow through the existing events feed —
production category, translated labels ×4, ok/warn/err tones; real
`Design handoff recorded` asserted in the case timeline (reload-safe).
No new queries, no caps broken. Workbench: no new buckets (no assignee
semantics; org-wide scans would break the bounded-query contract) —
deferred as documented human decision; no fake counters.

## G. Security

Matrix in `security-and-permissions.md`: 401/404/409/422/403 all
verified HTTP except member-without-permission (service-level Forbidden
×4 + route policies as HTTP enforcement). No orgId trust, no new perms,
no admin bypass, blind-404 preserved, file auth untouched.

## H. Testing (exact Batch82 results)

- `dotnet test IntegrationTests` → **434/434** (426 + 8 new), 0 failed
- `dotnet test UnitTests` → 77/77; `ArchitectureTests` → 8/8
- `npm run test:unit` → 27/27; `tsc` clean; `vite build` success
- Mocked full → **65/65** (62 + 3 new batch82, telemetry green)
- Real `:5299/:5290` → `studio+design` **12/12** (regression),
  `handoff.spec` **2/2** (create+history, supersede)
- Bugs found BY tests and fixed: task-list `{items,total}` shape crash
  (B82-01 P1), stray-paren TS1005 (B82-02 P3), missing M76 on E2E DB
  (process), done-message clearing + disabled-button test flow (UX/test).
- Blocked: parallel-race proof, physical devices, full 47-spec gate
  (scoped Studio-adjacent gates instead — stated, not faked).

## I. Database

M76 only: `cases.DesignHandoffs` + 3 indexes (incl. filtered unique) +
matching snapshot + EF config + query filter. Applied to Test (auto) and
Test_E2E (approved script). Dev/Prod never contacted.

## J. Remaining Work

- P0: none.
- P1: none (B82-01 fixed + regressed).
- P2: parallel-race proof (R1); incoming-handoff ownership (R2, needs
  human workbench decision); R-shell stall (R5, pre-existing).
- P3: newer-version badge (R3); preflight TOCTOU note (R4, mitigated);
  device pass (R6); normalization drift watch (R7).
- Human decisions: workbench buckets, notification events, pilot
  sign-offs (environment/ops/training).

## K. Readiness

**Internal-review candidate** (one step up from Batch81's
integration-incomplete): the transfer loop is durable, authorized,
tested end-to-end on isolated infrastructure, and traceable in Case360.
Not pilot: workbench/notification decisions + device pass + human/ops
approvals remain. No clinical/manufacturing/regulatory claims made —
the handoff record states its non-approval nature in the UI, docs, and
domain comments.

## L. Next 10 Engineering Actions

1. Human decision: handoff workbench buckets (case-scoped compose).
2. Human decision: handoff-created notification (recipient rules).
3. Parallel-race test for the duplicate 409 (deterministic sync).
4. Newer-version badge on tasks with handoffs (data rule exists).
5. Physical-device pass for the handoff panel.
6. Real-GPU repro of the R-shell stall (pre-existing, shell-owned).
7. Large-model handoff preflight timing (50MB+/2M-tri).
8. Review-context enrichment (pin state per handoff, read-only).
9. Pilot-readiness checklist with human sign-offs.
10. Batch83 scoping from the P2/P3 backlog above.
