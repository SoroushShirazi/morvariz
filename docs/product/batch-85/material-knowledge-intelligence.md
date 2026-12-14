# Batch85 — Material Knowledge Intelligence (implemented)

Materials connect through links, not duplication:

- `TechDocLink(TargetKind=InventoryItem)` ties any document to a
  stocked Batch84 item (manufacturer/product-code identity). The
  inventory item detail panel renders `LinkedDocs` (released +
  verified first, deterministic), with gap notes when nothing is
  linked or nothing is verified.
- The product record's `InternalItemId` preserves the external ↔
  internal mapping without merging identities.
- `KnowledgeAdvisor.GetContextAsync` returns linked docs with source
  refs (`knowledge-doc`, `knowledge-revision`) plus derived notes
  (counts only — no suitability inference, no clinical recommendation,
  no compatibility claims).

Change impact: affected records are exactly the link set (queryable
per target); the system shows the relationship and requires the
existing authorized human workflow for quarantine/replace/release —
no automatic material action on new revisions.
