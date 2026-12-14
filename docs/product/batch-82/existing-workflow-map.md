# Batch82 — Existing Workflow Map (source-traced)

## Case lifecycle (`CaseService`, `Cases/Case.cs`)

`∅→Draft` (create) → `Submitted` → `Accepted` (+snapshot) / `Rejected` →
`Submitted` (revise, immutable `CaseRevision`) → `Accepted` →
`Completed`; `*→Cancelled` (not Rejected/Cancelled/Completed);
`Accepted` line-cancel; `Assign` (non-terminal). Terminal: Completed,
Cancelled, Rejected (rejected cases are dead — no production).

## Asset lifecycle (`DigitalAssetService`, `Files/DigitalAsset.cs`)

Upload (`assets.upload`, optional `caseId` + `supersedesAssetId`) →
linked via `CaseAssetLink` (attach idempotent-409, detach 404-if-missing)
→ soft-delete (bytes first, then flag, idempotent). Version = predecessor
chain (`Version = pred+1`, filtered unique index = at most one
successor, identical-SHA + has-successor rejected with byte cleanup).
No superseded flag; old rows stay readable/linkable.

## Review layer (disconnected from Production by design)

`DesignApproval{AssetId, AssetVersion}` immutable decision → explicit
`CaseDesignPin` (idempotent, never auto). `DesignRevisionRequest{AssetId,
AssetVersion, Open→Resolved|Rejected}` terminal, never auto-closed by
new versions. Both pin exact versions; neither is read by Production.

## Production (`ProductionService`, `Cases/Production.cs`)

Accepted-case-only gate. `Open→InProgress` (assignee + skill + deps
Completed) → `Blocked` ⇄ `InProgress` → `Completed` (note + checklist,
deps, subtasks guardrails); `Open|Blocked→Cancelled` (`tasks.cancel`).
Subtasks single-level. Reassign non-terminal (skill re-checked). Bulk ≤50
with per-record outcomes.

## QC → rework (`RecordInspectionAsync`, `CreateReworkAsync`)

`quality.inspect` records immutable `Pass|Fail` (Fail needs reason,
optional same-case `TaskId`); history `case.qc-passed|failed`; Fail
notifies task/case assignee. `tasks.create` makes `Rework` task with
`SourceInspectionId` — idempotent per inspection (returns existing).
No approval gate on Start/Complete/QC-pass; no version reference.

## Case360 (`CaseDetail.tsx`)

Event-sourced: `GET /cases/{id}/events` is the sole timeline source;
`eventLabel`/`eventCategory` map `case.*` codes (task/file/QC keep
server text). Sections: summary, preflight, chart, lines, production,
desk, finance, shipments, feedback, materials, reservations, status,
files (Studio deep links for parsable models), approvals, reviews,
revisions, history (filter all/status/production/files), notes.

## Workbench + Production Center

Workbench: `GET /workbench/overview` + `GET /workbench/items?bucket=`
(11 buckets, perm-gated, bounded merges/caps). Production board/mine/
deadlines/workload: `tasks.read`-scoped searches + case joins; links to
`#task-{id}` anchors and job-pack. No handoff queries exist yet.

## The gap (why Batch82 adds one entity)

```
Asset v3 → (nothing) → Task → Inspection → Rework task → (nothing)
Approval@1.2 pins v2 ─┘  Production sees: case Accepted. Only.
```

`DesignHandoff{case, asset@version, task?}` closes the gap without
touching any existing state machine: handoff creation is additive,
supersede/cancel are handoff-local transitions, and QC/rework/task flows
are unchanged — they gain traceability because the handoff row joins
them.
