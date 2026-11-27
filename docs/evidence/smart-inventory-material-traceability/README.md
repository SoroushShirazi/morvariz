# Phase 33 — Smart Inventory & Material Traceability

This folder contains the implementation evidence for the Phase 33 vertical
slices that were actually delivered. It is deliberately explicit about the
scope that remains unimplemented.

## Delivered

- One authoritative stock ledger reused and extended; no parallel balance.
- Item tracking policy, item lifecycle status, barcode uniqueness, expiry and
  inspection requirements.
- Explicit, dated, dimension-checked unit conversions; entered unit and
  conversion retained on every movement.
- Storage location hierarchy and quarantine classification.
- Lot master with supplier/manufacturer lot provenance, receipt link, expiry,
  inspection state and quality state.
- Quality acceptance/rejection/quarantine/release through the existing quality
  hold authority (`InventoryLot` scope).
- Lot-aware receiving, receipt idempotency, base-unit storage.
- Reservation-aware physical issue; reservation `Fulfilled` status.
- Actual consumption, return-to-stock, return-to-quarantine and waste
  dispositions with quantity reconciliation.
- Forward trace, backward trace and recall-impact read model with explicit
  completeness notes.
- Overview and shortage read models derived from the ledger.
- Cycle count sessions with location/item/lot scope, blind count, variance
  review, stale-stock rejection and authorized `Adjust` posting.
- Authorized lot disposal with reason/process reference, unreserved-stock guard,
  idempotency, negative `Waste` movement and `Disposed` state.
- Full React workspace at `/org/{orgId}/inventory-center` with catalog,
  receiving, lots/quality/trace, issue/consumption, cycle count, disposal,
  English/German/Persian/Arabic copy, RTL and tablet layouts. Legacy
  `/inventory` remains.
- 26 real browser screenshots in `screenshots/`.

## Not delivered (see `LIMITATIONS.md`)

Serial tracking, goods-receipt documents/put-away, put-away tasks, picking,
kitting, material requirements/BOM/substitution, FEFO/FIFO auto-allocation,
replenishment policies, lot split/merge, recall case
entity/workflow, lot documents/certificates, environmental monitoring, scanner
hardware integration, valuation, Control Tower/scheduling wiring, Traveler
consumption source. Cycle count supports location/item/lot scopes but not
multi-counter planning or zero-stock lines. Disposal has no multi-step approval
or external destruction manifest. Concurrent posting is protected in
code but not covered by an automated contention test.

## Evidence documents

- `DISCOVERY.md` — verified baseline and reuse decisions
- `ARCHITECTURE.md` — source of truth, ledger, lots, quality, units, UI
- `STATE-MACHINES.md` — implemented states and explicit gaps
- `API.md` — routes, bodies, permissions, validation, idempotency
- `DATABASE.md` — `M108`–`M110`, tables, indexes, targets
- `TRACEABILITY.md` — forward/backward/impact and conservation
- `QUALITY-AND-RECALL.md` — authority and recall foundation
- `OPERATIONS.md` — operating procedures
- `LIMITATIONS.md` — unimplemented scope and technical gaps
- `PHASE29/30/31/32-INTEGRATION.md` — implemented vs contract-only
- `REQUIREMENTS-MATRIX.md` — requirement/implementation/test matrix
- `SCREENSHOTS.md` — screenshot metadata
- `STAGE5-DISPOSAL.md` — authorized lot disposal evidence
- `STAGE6-CYCLE-COUNT.md` — cycle-count slice evidence
- `FINAL-REPORT.md` — full handoff report and acceptance summary
- `CONTINUATION.md` — exact repository/test state and next implementation task

## Test results (executed)

Backend build:

```
dotnet build DentalLab.slnx -v:minimal
Build succeeded. 0 errors.
```

Unit tests:

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build -v:minimal
Passed: 424, Failed: 0, Skipped: 0
```

Integration tests (isolated `DentalLabOs_Test_Mp26` at `M110_InventoryDisposal`):

```
$env:DentalLab_TestConnection='Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build -v:minimal
Passed: 709, Failed: 0, Skipped: 0
```

Architecture tests:

```
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --no-build -v:minimal
Passed: 10, Failed: 0, Skipped: 0
```

Frontend:

```
cd frontend
npm run typecheck        # passed
npm run check:i18n       # 4329 keys × 4 locales, 0 problems
npm run build            # passed
```

Browser E2E (isolated API 5299 + web 5173 + `DentalLabOs_Test_Mp33_E2E`):

```
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp33_E2E'
$env:E2E_WEB_URL='http://127.0.0.1:5173'
npx playwright test e2e/mp33-evidence.spec.ts --project=desktop-1280
2 passed

npx playwright test e2e/mp33-count-evidence.spec.ts --project=desktop-1280
1 passed
```

The lifecycle E2E includes disposal and expects the balance to drop accordingly.
Total Phase 33 browser E2E: **3 tests passed**.

- Test 1: item → conversion → location → receipt → inspection → reservation →
  issue → consumption → return → waste → forward/backward trace → quarantine →
  release → impact → tablet → Persian RTL.
- Test 2: cross-tenant lot/issue denial, tenant lot list isolation,
  unauthenticated overview 401.

## Acceptance matrix

| Gate | Result | Evidence / gap |
|---|---|---|
| A Discovery | **PASS** | `DISCOVERY.md`; baseline verified before changes |
| B Catalog | **PARTIAL** | Item, category text, base unit, tracking, barcode, status, expiry/inspection; no variant/specification model or item update of tracking mode |
| C Ledger | **PARTIAL** | Single ledger, immutable movements, idempotency, serializable issue, cycle-count reconciliation via Adjust; no reversal/correction API, no stored projection reconciliation, no automated contention test |
| D Warehouses/locations | **PARTIAL** | Hierarchy, quarantine, tenant scope, derived positions; no capacity/storage compatibility; transfers remain legacy atomic |
| E Receiving/lots | **PARTIAL** | Lot receipt, provenance, inspection, acceptance/quarantine; no goods-receipt document, partial receipt allocation or put-away |
| F Reservations/production | **PARTIAL** | Reservation, issue, partial fulfillment, shortage explanation; no FEFO/FIFO allocator, material requirements, picking or substitution |
| G Consumption/disposition | **PARTIAL** | Manual actual consumption, return/stock, return/quarantine, waste, authorized lot disposal; no Traveler source, no multi-step disposal approval |
| H Traceability/recall | **PARTIAL** | Forward/backward/impact, quality holds; no split/merge genealogy, no recall entity/workflow, no finished-product link |
| I Integrations | **PARTIAL** | Phase 32 references legacy Consume/Waste movements only; Phase 29/30 contract only; Phase 31 absent |
| J Security | **PASS (tested scope)** | Tenant isolation, permission checks, quality authority separation; no dedicated branch-role matrix test |
| K Frontend | **PARTIAL** | Real routes/data, RTL, tablet; no automated axe/accessibility audit; several future workspaces absent |
| L Testing/reliability | **PARTIAL** | 424 unit + 709 integration + 10 architecture + 3 E2E pass; no automated concurrency or accessibility suite |
| M Database/release | **PARTIAL** | M108–M110 applied to isolated test DBs; dev DB untouched; migration from M103 not exercised; rollback not tested |
| N Evidence | **PASS** | 26 real screenshots, exact commands/counts, limitations and Git state recorded |

Phase 33 is therefore **not complete** against the full prompt. It is a
verified, usable foundation with the gaps above stated honestly.

## Migration / database status

- Latest migration: `M110_InventoryDisposal` (on top of `M109_CycleCount` and `M108_SmartInventory`).
- `DentalLabOs_Test_Mp26`: at `M110_InventoryDisposal`.
- `DentalLabOs_Test_Mp33_E2E`: at `M110_InventoryDisposal`.
- `DentalLabOs_Dev`: still at `M103_UniqueEmail`, not modified.
- No production database was accessed.

## Git status

All Phase 33 changes remain uncommitted working-tree changes on
`release/dentallab-os-1.1.0` (HEAD `b6277ad`), alongside the pre-existing
uncommitted Phase 32 changes. Nothing was committed or pushed.
