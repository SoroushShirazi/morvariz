# Batch85 — Baseline & Knowledge Domain Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 277 dirty entries (Batch84 work preserved).
- Only foreign `:5173` (PID 17168, calm-wolf) listening; verified by PID +
  command line, never touched. No own servers running.
- No commits, pushes, resets, or destructive ops. Dev read-only always.

## Knowledge-domain discovery (source-verified)

**No knowledge domain exists.** Parallel audit (`src/` class/filename
grep for Document/Article/Wiki/Manual/Help/Faq/Knowledge/Training/
Procedure/Guidance/Handbook/Library): zero hits — only incidental
`manual`/`guidance` word uses, no entity. No KB/wiki/article/FAQ/
training/procedure/handbook store in `src/` or `docs/product/`.

**Adjacent infrastructure to reuse (not duplicate):**

- `DigitalAsset` (M07): metadata + SHA-256 + soft-delete + version chain;
  bytes in `IFileStore`, never SQL. TechDoc revisions reference assets
  by id — no second document storage.
- `Equipment` registry + `MaintenanceOrder` + `EquipmentAssetLink`
  (G14-S1/B75); `InventoryItem` + manufacturer/product-code (Batch84);
  `CatalogItem` product master; procurement receipts/suppliers.
- `LaboratoryCopilotService` (Batch47): deterministic, permission-aware,
  evidence-grounded assistance precedent — Batch85 advisor follows the
  same rules (no model calls, sources on every answer).
- `PermissionCatalog` + `perm:` dynamic policies: new
  `knowledge.read/manage/verify/approve` strings added; Administrator
  role seeded with them; dentist portal ceiling untouched.
- Audit (`IAuditWriter`), suspend-guard (`EnsureWritableAsync`
  pattern), RowVersion concurrency, blind-404, `ValidationFilter<T>`.

## Domain map (only supported relationships)

Manufacturer → (manufacturers table) → KnowledgeProduct
(manufacturer FK + optional InternalItemId → inventory) → TechDocument
→ TechDocRevision (asset → DigitalAsset, or external URL reference
only, never fetched) → TechDocStep (per revision) → TechDocLink
(target: inventory item | equipment | catalog item | procedure doc,
existence-validated same-org at link time).

Deliberately NOT built: compatibility inference, tolerance tables,
regulatory claims, vendor SDK connectors, scraping/restricted-doc
redistribution, second search/storage/notification systems.
