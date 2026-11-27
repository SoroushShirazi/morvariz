# MASTER Batch77 Report — Advanced Inventory, Materials & Procurement

## 0. Scope note

Batch74 is absent in this worktree (deferred, per prior reconciliation).
Batch75/76 verified from actual repo state (`docs/product/batch-75|76/`
present; Batch76 mobile + 3D program preserved untouched).

## 1–2. Reconciliation & architecture

See `baseline-and-inventory-inventory.md` and
`inventory-and-procurement-architecture.md`. Capability matrix result: no
duplicate ledgers/entities built; 6 narrow gaps addressed with additive
predicates + UI composition. No schema change, no migration.

## 3. 25 genuinely implemented, deduplicated improvements

**Materials Command Center (5):** (1) open-requests live total card;
(2) orders-awaiting-receipt card (Sent + PartiallyReceived exact totals);
(3) active-reservations card; (4) stock-records card; (5) drill navigation
into pre-filtered procurement views.

**Item Catalog (5):** (6) server `sort=name|sku|newest` (default Sku);
(7) sort validation error contract; (8) URL-committed sort select;
(9) expandable item detail — authoritative per-location balances;
(10) detail activity counts + order references via the new item filter.

**Movement traceability (5):** (11) server `reservationId` filter;
(12) movement row source links (catalog item, case + task anchor,
reservation trace trigger); (13) reservation trace dialog (reservation +
its movement chain); (14) movement `moveItem` URL filter enabling
`inventory?moveItem=` deep links; (15) bounded guarded movements CSV
(200 rows, disclosed, shared formula-guard builder).

**Procurement (5):** (16) supplier `supQ` URL search + reset;
(17) request `reqStatus` URL filter + reset; (18) order `ordStatus` URL
filter + reset; (19) order `ordItem` filter (new server join) + reset;
(20) request→order deep link (same-org `requestId` match only).

**Reporting / palette / mobile (5):** (21) reports purchase-request counts
+ drills; (22) reports purchase-order counts + drills; (23) reports
reservation counts + drills; (24) palette stock-items group;
(25) palette suppliers group. Tab-bar 44px + all new UI in Batch76
responsive patterns (counted within the 5 reporting/mobile items as the
mobile-compliance evidence, not as extras).

**Reused/verified (not counted):** receiving ledger + match guards,
reservation lifecycle + concurrency, demand outlook, supplier intel,
lot trace, availability formula, unit vocabulary, audit, suspension
guards. **Not built (documented):** stock count, auto-replenishment,
supplier scores/prices, valuation, expiry/serial, compatibility,
Workbench kinds — see `known-limitations-and-business-decisions.md`
(D1–D7).

## 4. Files, APIs, database

- Backend (additive, no migration): `InventoryStores` ports + stores,
  `InventoryService`, `ProcurementService`, `ProcurementStores`,
  `Api/Inventory/{Dtos,Endpoints}`, `Api/Procurement/{Dtos,Endpoints}`.
- Frontend: `pages/Inventory.tsx`, `pages/Procurement.tsx`,
  `pages/Reports.tsx`, `components/layout.tsx`, `i18n/strings.ts`
  (+11 keys × 4 langs).
- Tests: `tests/.../Batch77InventoryTests.cs` (3),
  `frontend/e2e-mock/batch77.spec.ts` (4); test-side scoping updates to
  `e2e/{procurement,inventory,inventory-paging}.spec.ts`.
- Database: zero schema changes; Test writes only (synthetic users);
  Dev read-only throughout.

## 5. Verification

Backend 506/506 (421 integration + 77 unit + 8 arch). Mocked 49/49
(4 new). Real isolated-stack: inventory, procurement, paging, reports —
desktop + mobile green. `tsc` clean, `vite build` success. Details in
`test-results.md`; security in `security-and-tenant-verification.md`.

## 6. Close-out

No commits, no pushes, no destructive ops. Servers reaped (own PIDs only);
ports verified free except the pre-existing foreign `:5173`. No P0/P1
introduced. Active effort this session: implementation + verification +
docs in a single continuous work block (no simulated time claimed).
Do NOT start Batch78.
