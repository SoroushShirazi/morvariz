# Batch83 — Operations Control Tower

Built inside the existing Workbench + Production Center; no new app.

## What changed in Workbench

- Two buckets: `handoff-incoming` (org-wide Active handoffs with no
  task, bounded newest-100 store cap, paged in memory) and `rework-team`
  (Open rework across assignees, native paging). Both require
  `tasks.read`; denied → Forbidden (never empty-masked).
- Overview counts extended with the two team numbers (null when gated —
  old clients ignore unknown fields; old mocks still pass).
- Handoff items link to `#case-handoffs` (the record list); rework items
  keep the `#task-` anchor convention. Kind label `Handoff` ×4.

## What did NOT change

- Production Center tabs/queries untouched (already the destination).
- No workbench bucket for "designs ready for handoff" — no valid
  backing query without per-case fan-out (documented refusal).
- No notification changes (no new events; existing assignee/QC-fail
  coverage stands).
- No bulk actions, no rotation, no workload limits.

## Queue contract (all buckets)

Stable id, case ref (nullable by convention), operation label, real
state, responsible = server-side ctx only, org context from ctx, last
update = `CreatedAtUtc`, destination = authorized link. Bounded paging
(`1..200`, default 50/25); deterministic sorts (`created`/`due`).
