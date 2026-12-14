# MASTER-BATCH-75-REPORT — Advanced Equipment & Maintenance Management

## Reconciliation
Batch74 absent in this worktree (`docs/product/batch-74/` missing) — recorded,
no conflicts possible. All work builds on pre-existing G14-S1 contracts.

## Tracks delivered (10/10, no invented policies)
1. **Registry** (5): server q/status/location search; URL filters + pills +
   saved views; status counts; creator attribution + audit links; copy-link +
   CSV export.
2. **Command center**: org-wide queue endpoint (cap 200) + filtered queue
   section + truncation disclosure; status pills.
3. **Lifecycle**: creator/closer attribution; 409/guard behavior preserved;
   refresh chains extended; no state-machine change.
4. **Scheduling**: upcoming-30d week-grouped schedule from stored DueDates;
   queue due-range filters. No recurrence invented.
5. **Issues/downtime**: out-of-service as issue records (+counts/reasons);
   retired terminal enforced; downtime stats refused (no data).
6. **Files**: `EquipmentAssetLinks` table + link/unlink/list endpoints +
   documents UI (preview/download/unlink/link dialog); duplicate → 409;
   blind cross-org; audit rows.
7. **Inventory**: documented boundary (no relation exists; no inference).
8. **Production**: documented boundary + visible machine/work linkage where
   real (names on queue rows); no fake edges.
9. **Search/QR**: palette equipment group (bare-array tolerant fetch);
   copy-link instead of QR (no dep); responsible-user attribution.
10. **Reporting**: equipment + maintenance `ArrayCounts` sections with drill
    links + truncation note; registry CSV export.

## Improvement count (deduplicated, functional only): 28
Search backend 1, registry UI 5, queue endpoint+UI 3, schedule 2, lifecycle
attribution/refresh 3, asset links backend 3 + UI 4, copy-link 1, CSV 1,
palette 2, reports 2, audit links 1. (Counts exclude reused-unchanged flows.)

## Files changed
Backend: `Domain/Equipment/Equipment.cs` (+link entity), `EquipmentConfigurations.cs`
(+link config), `OperationsDbContext.cs` (+DbSet), `Ports/EquipmentStores.cs`
(+2 store contracts), `Infrastructure/.../EquipmentStores.cs` (+3 impls),
`DependencyInjection.cs` (+link store), `EquipmentService.cs` (search, queue,
assets, creator field), `Api/Equipment/Dtos.cs` (+1), `Validators.cs` (+1),
`Endpoints/EquipmentEndpoints.cs` (+5 routes), `Program.cs` (+1 validator).
Migration `M75_EquipmentAssetLinks` (new table only — verified; pre-existing
untracked AddNotificationCenter scaffold untouched).
Frontend: `Equipment.tsx` (overhaul, narrow patches), `Reports.tsx`
(ArrayCounts + 2 sections), `layout.tsx` (palette group), `FilterViews.tsx`
(scope), `strings.ts` (14 keys ×4), `e2e/equipment.spec.ts` (+filter test,
+link test), `e2e-mock/equipment75.spec.ts` (new, 2 tests).
Docs: 15 files in `docs/product/batch-75/`.

## Verification
- `dotnet test`: 77 + 8 + 418 = **503/503**.
- Mocked: **37/37**. Real E2E equipment: **2/2** on isolated E2E DB stack.
- `tsc` clean; `vite build` unchanged (no new deps).
- Kestrel/ports: own servers reaped, `:5173` foreign intact (see final report).

## Open items → known-limitations doc (6 business decisions, no P0/P1).
