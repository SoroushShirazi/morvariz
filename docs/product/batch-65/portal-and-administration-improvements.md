# Portal & Administration Improvements (Batch65, Non-3D 3–4 + 8 + N1)

- N1 Inventory reservation cross-links (`Inventory.tsx`): `itemSku` → `/org/:id/catalog/:itemId`, `caseNumber` → `/org/:id/cases/:caseId` (both ids already in the payload; plain text before). Verified: tsc + build.
- N3 Shipments created date (`Shipments.tsx`): `createdAtUtc` (previously fetched but unused in rows) shown localized via `formatDateTime(..., lang)` next to clinic/method/tracking. Verified: tsc + build.
- N4 Finance ledger localized date (`Finance.tsx`): raw `slice(0,10)` replaced with `formatDateTime(r.createdAtUtc, lang)` (portal-established pattern; DateOnly due-dates intentionally left raw elsewhere to avoid timezone day-shift). Verified: tsc + build.
- N8 Import job timestamps (`Import.tsx`): `createdAtUtc` added to job rows via `formatDateTime` (field present, previously undisplayed). Verified: tsc + build.

Out of scope / deliberately unchanged: portal file inputs stay accept-free (server allowlist is the source of truth; guessing extensions could block legitimate scans); audit outcome filtering needs a backend param (no backend change in this batch); Ops/Release bare Empties remain the translated generic (acceptable).
