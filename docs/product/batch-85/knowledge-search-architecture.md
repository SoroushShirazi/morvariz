# Batch85 — Knowledge Search Architecture (implemented)

Server-side, bounded, deterministic, permission-aware:

- `GET /orgs/{id}/knowledge/search?q&kind` → manufacturers (25) +
  products (25) + documents (50), each sorted (name/title, created).
  `q` required (1–100 chars); `kind` ∈ all|manufacturer|product|
  document (invalid kinds rejected, not silently widened).
- Tenant isolation: every store query is org-scoped; results compose
  only same-org rows (tested with two orgs).
- Permission-aware: Restricted docs excluded for read-only members
  in search, detail (blind 404), context, and queue; verifiers see
  all via `knowledge.manage|verify|approve` (owner always).
- No snippets of file bytes: results are metadata (titles, codes,
  status, revision) — the asset bytes stay behind the existing
  asset-download authorization.
- Equipment/material full-text stays in their registries; knowledge
  resolves them as link targets (federated, no second index).
  Empty states + diagnostics (validation messages) in UI.
