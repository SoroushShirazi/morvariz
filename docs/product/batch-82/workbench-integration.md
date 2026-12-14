# Batch82 — Workbench Integration (deferred by design)

Investigated `WorkbenchService` (read-only composition over existing
searches; recipient always server-side ctx; bounded merges/caps).

Decision: **no new workbench buckets**. Reasons:

- A handoff has no assignee — the "mine/unassigned" bucket model doesn't
  fit. Candidate buckets ("incoming handoffs", "newer revision than
  handoff") would need org-wide handoff scans or per-case fan-out,
  breaking the service's bounded-query contract.
- The operational need is already served where the work happens: the
  Studio panel (create/list/cancel per case+version), the case handoff
  list, and task anchors. Every actionable item there has an authorized
  destination link today.
- No fake counters were added (a count without a backing query would
  violate §10's core rule).

If a human/business decision later wants handoff buckets, the backing
query must be a case-scoped handoff search composed like the existing
task buckets — not an org-wide scan. Recorded as future work, not built.
