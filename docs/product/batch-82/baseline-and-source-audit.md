# Batch82 — Baseline & Source Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 241 dirty entries (Batch79–81 work preserved).
- Only foreign `:5173` (PID 17168, calm-wolf) listening at start; verified
  by PID + command line, never touched. No own servers running.
- No commits, pushes, resets, or destructive ops. Dev read-only.
- Batch81 docs: `docs/product/batch-81/` 17 files (MASTER included).

## What was inspected (no behavior assumed)

Three parallel source audits (evidence in `existing-workflow-map.md`):

1. **Case + Asset + File domain** — `Case` aggregate (`Cases/Case.cs`),
   `DigitalAsset` + `CaseAssetLink` (`Files/DigitalAsset.cs`), notes /
   approvals / pins / revision requests, `DesignApprovalService`,
   `DesignRevisionService`, `CaseService` transitions, `AssetEndpoints`,
   `CaseEndpoints` routes + permissions, EF configs + tables, `LocalFileStore`.
2. **Production + QC + Rework** — `Production.cs` (tasks, checklist,
   dependencies, comments, inspections, saved views), `ProductionService`
   (all transitions + guards), `CaseEndpoints` production routes, EF
   configs, migrations through M75.
3. **Frontend** — Studio page (measurements/notes/versions/compare, no
   handoff calls), CaseDetail (nav sections, event-sourced history),
   Production Command Center + Workbench (query sources, links),
   permission-guard pattern (server is authority), handoff string search
   (3 hits, none a case/studio handoff flow).

## Headline findings

- **No handoff entity exists** (`handoff|Handoff` in `src/`: 1 hit, a code
  comment about planning). Production tasks carry no `AssetId` /
  `AssetVersion` / `HandoffId`; the sole file touchpoint is
  `TaskComment.AttachmentAssetId` (display ref, must already be linked
  to the task's case, no version pin).
- **Versioning exists but is disconnected from Production**:
  `DigitalAsset{SupersedesAssetId, Version}` chains (filtered unique
  index = at most one successor), `DesignApproval{AssetId, AssetVersion}`
  and `DesignRevisionRequest{AssetId, AssetVersion}` pin exact versions,
  `CaseDesignPin` is explicit-only. `ProductionService` never reads any
  of them; production readiness today is "case is Accepted" only.
- **State machines are explicit and guarded** (suspended-org blocks,
  blind-404 org/case scoping, RowVersion on tasks/checklists/views/pins,
  idempotent rework per inspection, append-only inspections/notes/events).
- `quality.override` + `capa.manage` are catalog-only (zero usages); no
  override/CAPA flow exists — not invented.
- No `If-Match`/ETag at HTTP; EF optimistic concurrency maps conflicts
  to "refresh and retry" (last-write-wins at HTTP, fail-safe at save).
- Workbench is read-only composition over existing searches; recipient is
  always server-side ctx. Notifications: task-assigned, QC-failed,
  rework-created (B68); no fan-out.

## Design direction (from evidence, not preference)

Smallest additive model: one new `DesignHandoff` aggregate
(case-scoped, exact asset version, optional receiving task, explicit
supersede link, Active/Superseded/Cancelled, RowVersion) + service +
endpoints + EF config + migration + history/audit events. Reuse: asset
version chain, approval/revision pins (read-only context), task + QC +
rework flows unchanged, event-sourced CaseDetail history, existing
permission/tenant/suspension/concurrency conventions. No workbench
buckets (no assignee semantics on a handoff), no new notification events
(task-assignment + QC-fail already cover the human loop) — both deferred
as documented human decisions.
