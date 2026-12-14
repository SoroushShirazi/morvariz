# Batch82 — Production Integration

No parallel board. The existing Production Command Center is the
destination; handoffs only add traceability to it.

- **Incoming visibility**: handoff with `TaskId = null` lists on the case
  (`GET /cases/{id}/handoffs`) as unlinked/incoming. Case-scoped, bounded
  (per-case list, newest first — no unbounded org-wide query).
- **Task link**: handoff carries `TaskId` (same case, non-terminal,
  verified at create). Task → handoffs via `?taskId=` filter. Studio panel
  links each handoff to `/cases/{caseId}#task-{taskId}` (existing anchor
  convention).
- **State machine untouched**: Start/Block/Unblock/Complete/Cancel,
  skill + dependency + checklist + subtask guardrails all unchanged.
  Verified: `Batch78ProductionTests` + full backend suite still green
  after Batch82 (see `test-strategy-and-evidence.md`).
- **Newer-version warning**: inherent in the list — if the asset's current
  `Version` exceeds every handoff's `AssetVersion`, the newest upload is
  by definition not yet handed off. (UI badge is future work; the data
  rule is documented here, not faked in the UI.)
- **Deep links**: existing authorized Studio links reused
  (`/studio?caseId=&assetId=`); no new file endpoints.
