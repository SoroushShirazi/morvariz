# Batch85 — Manufacturer & Product Directory (implemented)

Manufacturers (`Manufacturers`, UX org+name) and products
(`KnowledgeProducts`, UX org+manufacturer+name) are organization-curated
identity records: names, codes, countries, websites stored verbatim.
The system never invents them (UI has no seed/import) and never
verifies existence — verification applies to *documents* only.

- Internal link: `KnowledgeProduct.InternalItemId` → inventory item
  (validated same-org at write time); the external identity is never
  replaced by the internal code.
- Writes need `knowledge.manage`; reads `knowledge.read`. Blind 404
  cross-org; suspended orgs block writes; RowVersion concurrency.
- Endpoints: org-scoped search/list/create + id-scoped get/update.
  Search is bounded (50), deterministic (name, created).
- Manufacturer ≠ supplier ≠ distributor: suppliers/vendors stay in
  procurement; no conflation anywhere in code or UI.
