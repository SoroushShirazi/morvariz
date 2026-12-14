# Feature 43 — Enterprise Multi-Branch Operations

Group 6 — Commercial / Enterprise · Feature 43 · Implemented in the Morvariz monolith.

## Scope (authoritative)

The repository defines no numbered component list for Feature 43. The canonical
scope (see DISCOVERY.md + TRACEABILITY.md) is the union of the authoritative
sources — the 50-feature audit (§Feature 43, H. Remaining work), the official
backlog §P1-07, and the domain docs:

1. **Branch security boundary** — `BranchScope` policy enforced server-side.
2. **Branch-scoped roles / row filters** — data scope for branch-scoped
   memberships; roles stay org-wide.
3. **Transfer acceptance** — Pending → Accepted/Declined lifecycle for case
   branch transfers (M120).
4. **Consolidated statements** — per-branch finance + org totals, derived from
   existing billing (no new ledger).
5. **Cross-branch capacity** — active cases + active workcells + scheduled
   allocations per branch/window.
6. **Branch context UX** — explicit scope pill + per-branch tabs (no silent
   session switcher).

## Entry points

- **Backend:** `CaseBranchService` (request/accept/decline/pending),
  `EnterpriseService.GetBranchFinanceAsync/GetBranchCapacityAsync`,
  `BranchScope` policy, `CaseBranchService`/`CaseService`/`WorkcellService`
  scope guards; endpoints under `/enterprise/*`, `/cases/{id}/branch-transfer`,
  `/branch-transfers/{id}/{accept,decline}`.
- **Frontend:** `EnterpriseCenterPage` workspace
  (`frontend/src/pages/EnterpriseCenter.tsx`) tabs: overview, branches,
  workcells, **transfers**, **capacity**, inventory, procurement, finance,
  network — gated by the existing commercial permissions (`cases.read`,
  `finance.read`, `tasks.read`).
- **Database:** M120 (4 additive columns on `cases.CaseBranchTransfers`),
  applied to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`.

## Verification snapshot (see TESTING-AND-VERIFICATION.md)

- Unit: `BranchScopeTests` 2/2 (full unit suite green).
- Integration: `BranchAccessTests` 4/4; full suite green (see FINAL-REPORT for
  the exact count on the verified run).
- Architecture: 10/10. Frontend: `tsc` clean, `check:i18n` 0 problems, build ok.
- Browser E2E: `mp43-evidence.spec.ts` 1/1 desktop-1280 with 7 genuine
  screenshots (EN, FA RTL, tablet 768, mobile 390).

## Known limitations

See KNOWN-LIMITATIONS.md (scope enforced on audit-named surfaces; equipment/
stock/procurement keep module rules; no per-branch role grants; no P&L targets;
no session switcher; no load benchmarks).
