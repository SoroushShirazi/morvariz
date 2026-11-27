# Batch82 — Design Handoff Domain Design

## Why a new entity (and nothing else)

No existing entity represents "version X of asset A on case C was
transferred into production". Candidates rejected with reasons:

- `TaskComment.AttachmentAssetId`: display ref, no version pin, no state.
- `DesignApproval`: immutable review decision, binds version — but review
  is not transfer; approvals exist without production and vice versa.
- `CaseDesignPin`: single pointer, no history, no task link.
- `ProductionTask`: no asset/version fields; adding them would rewrite the
  task lifecycle and every caller.
- `QualityInspection`: verdict-only, append-only, no input reference.

So: one new aggregate `DesignHandoff`
(`Domain/Cases/DesignHandoff.cs`), no changes to existing entities.

## Fields and rules

| Field | Rule |
|---|---|
| HandoffId / OrgId / CaseId | identity + tenant + case scope (blind 404) |
| AssetId + AssetVersion | exact version snapshot; server re-checks `asset.Version == AssetVersion` at create; never follows newer uploads |
| TaskId? | receiving task; same case, non-terminal; null = incoming (visible, unlinked) |
| SupersedesHandoffId? | same case, must be Active; becomes Superseded atomically in the same `SaveChanges` |
| Note? | ≤2000, operator remark only — never trusted metadata |
| Status | Active / Superseded / Cancelled; Cancel needs `tasks.cancel` |
| RowVersion | optimistic concurrency on cancel/supersede race |

Database: filtered unique index `(OrgId, CaseId, AssetId, AssetVersion)`
WHERE Active — duplicate-submit protection at the DB level (unique
violation → `ConcurrencyConflictException` → HTTP 409).

## What was deliberately NOT built

- No model-byte copying (references only).
- No clinical/manufacturing acceptance semantics (copy states this in UI
  + docs; preflight "ready" means *technically complete* only).
- No workbench buckets (handoff has no assignee; personal-bucket model
  doesn't fit — documented in `workbench-integration.md`).
- No new notification events (task-assigned + QC-fail already cover the
  human loop — documented in `architecture-dependency-map.md`).
- No auto-supersede (explicit link only; silent replacement is the exact
  failure mode §4 forbids).
