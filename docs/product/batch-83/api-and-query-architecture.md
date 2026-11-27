# Batch83 — API & Query Architecture

New surface (additive, bounded, permission-first):

- `GET /cases/{id}/operations/overview` (`cases.read`) — composes ~10
  existing service reads; failures degrade to `unavailable` sections
  (403 → named section; other errors → section omitted). No writes.
- `GET /orgs/{orgId}/operations/metrics` (`cases.read` route; per-metric
  perm gates inside) — ~20 `pageSize=1` totals + 3 store counts.
- `GET /workbench/items?bucket=handoff-incoming|rework-team` — existing
  generic items endpoint; new buckets resolved by the service switch.

Query principles applied: bounded paging everywhere (`≤200`, defaults
25/50); deterministic sorts; `AsNoTracking` + explicit-OrgId store
pattern; no N+1 beyond documented caps (rework-team uses native paging;
incoming caps 100 then pages in memory with total = capped count, stated
in code); no tenant-sensitive caching; no second read model (composition
over authoritative rows, synchronized by definition).
