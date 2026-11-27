# Batch83 — Global Record Search (federated, unchanged)

Decision: keep the `CommandPalette` federation; introduce NO backend
global endpoint.

- Palette searches 9 permission-guarded list endpoints (`pageSize=5`,
  403-tolerant, `q≥2`, debounced) — tenant isolation and permission
  filtering inherited per call. No cross-tenant leakage by construction.
- Handoffs/inspections are case-scoped records: discoverable via the
  case handoffs list, `#task-`/`#inspection-` anchors, and the two new
  team buckets — without a global enumeration endpoint that would need
  its own information-hiding rules.
- A global endpoint would have to re-solve blind-404 per resource type;
  the cost/benefit does not justify it for an operations view whose
  entry point is always a case or a bounded queue.

If a future batch needs cross-case record lookup, it must reuse the
per-endpoint permission model (like the palette) rather than a
privileged search index.
