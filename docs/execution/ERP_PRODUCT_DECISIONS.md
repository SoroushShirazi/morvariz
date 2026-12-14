# Morvariz — ERP Product Decisions (Phases 50–61)

Binding product decisions found in code/reviews. New decisions append here with
date + HEAD. Rules: no fake data, no invented policy, finance numbers sourced,
server-side authz, additive migrations only with explicit approval.

## Decided (verified in implementation)

1. 2026-10-30 — Portal ceiling is exactly `portal.read` + `portal.orders.create`
   (HEAD `462e091`). Dentist role keeps the ceiling; pre-existing roles backfilled
   additively. `portal.approve` stays unused until Phase 46 semantics land.
2. Intake control: portal orders enter as Draft for lab triage; submit idempotent;
   duplicates warn, never twin (`DentistPortalScopeTests` + wizard E2E).
3. Clinic identity always server-derived from `PortalClinicId`; dentist derived by
   roster email match, explicit ids must belong to the scope clinic.
4. Portal catalog is price-stripped; `catalog.read` never granted to dentists.
5. Financial records immutable after issue: credit/refund flows, never rewrites.
6. Stock is an append-only movement ledger; counts derive.
7. Cross-schema refs are Guid-only (ADR-0008); services validate, no FKs.
8. Tenant isolation via `OrgId` + global query filters; cross-org access is blind 404.
9. Unknown org in workspace URL shows an access wall, not the workspace (Phase 49
   BUG-001); server remains the authority.
10. Estimates must be labeled; margins shown only with complete actuals (Phase 54
    gap recorded — no margin UI on incomplete data).
11. Automation may only notify/recommend until a rule engine with approval gates
    exists (Phase 58 gap). No auto state/finance changes by rules.
12. Integrations: file import is real; provider adapters marked "not configured"
    until credentials + adapters exist (Phase 59). AI likewise (Phase 60).

## Open (need owner/external input)

- O-1 Phase 54: recipe cost-basis + valuation policy + labor-rate authorization.
- O-2 Phase 58: rule scopes allowed to auto-transition (default: none).
- O-3 Phase 59: which providers (email/SMS/carrier/accounting) with credentials.
- O-4 Phase 60: AI provider contract + data-processing consent + allowed scopes.
- O-5 Phase 47/P1-4: scheduling semantics for calendar capacity planning.
- O-6 Phase 46: dentist approval semantics (grounded; awaiting implementation slot).
