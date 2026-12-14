# 04 — Database Migration Audit (M135–M137)

Status: NOT APPLIED HERE — investigation + decision only. No migration commands executed; no schema touched; no prod
involvement (isolated E2E DB only, migrated by setup script to M137 before this phase).

## Inventory (read-only)
- Files (untracked): `20261213115702_M135_TenantIndexes_SaasPrecision19`,
  `20261213120158_M136_BranchStockPinFilters`, `20261213124407_M137_CaseInvoiceIdempotencyKeys`
  (+ snapshot + designers). Backend audit notes active index hardening in the same band (M130 audit-actor, M103 email).
- Claimed content: tenant-index coverage (SaaS/precision), branch-stock pin filters, per-org idempotency keys
  (case/invoice `UX_…_Org_Key` + replay-or-409 — matches Application FanOut/idempotency posture in baseline).

## Checks required before any apply (NOT done — needs a maintenance window with stack down)
1. `dotnet ef migrations list` vs `__EFMigrationsHistory` on the target (Test, NOT prod, NOT E2E-with-data) — confirm
   M135–M137 are genuinely pending vs already applied.
2. Read each migration `Up()` for: destructive ops (DropColumn/DropTable — refuse), data motion, index sizes on large
   tables, lock risk.
3. Apply to a scratch Test restore → validate schema (indexes/uniques present) → run touched integration suites
   (SaaS/quota, branch/stock/pin, case→cash chain incl. `CaseToCashChainTests.cs` untracked) → record results.
4. Never modify an applied migration to fake sync; never run against prod/unknown.

## Paged helper (same decision as finalization)
`src/DentalLab.Api/Query/Paged.cs` exists, ~1 self-hit, zero endpoint call sites (re-grepped this phase). Wiring it
is a P1 hardening task (list handlers + analytics 20k pulls + EquipmentCenter push-down), NOT a migration. No change made.

## Verdict
M135–M137: PENDING-VERIFICATION (files present, unapplied here). Required path: scratch-restore apply + schema validation
+ targeted integration green, then stage. Paged: UNWIRED (helper present, no call sites).
