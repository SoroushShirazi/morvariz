# Batch82 — Case360 Traceability

CaseDetail history is event-sourced (`GET /cases/{id}/events` is the sole
timeline source) — handoff events flow through it with zero new queries:

- `case.handoff-created|superseded|cancelled` categorized `production`
  (history filter), translated labels (`evHandoff*` ×4), tones
  ok/warn/err respectively. Unknown codes still fall back to raw text.
- Existing sections already show the rest of the loop: production tasks +
  inspections (ProductionSection), approvals (ApprovalsSection), revision
  requests (RevisionSection), files with Studio deep links, measurement
  events. No section was duplicated; handoff entries link by detail text
  (`vN → task title`) and task anchors.
- Boundaries respected: per-case lists only (handoffs, tasks, events all
  case-scoped, newest-first, existing caps). Tenant + permission filtering
  inherited from the underlying services (history store org-pinned,
  `tasks.read`/`cases.read` gates).

Not manufactured: only persisted events render; review context
(`latestApproval`, open-review count) is read-only preflight info, never
a persisted claim.
