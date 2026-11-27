# Implementation Gap Analysis — Morvariz (evidence date 2026-10-19)

> ## Status update 2026-10-21 (this turn, supersedes the verdict below where marked ★)
> Baseline re-verified on the current tree: build 0/0, backend 161/161 (26+4+131),
> E2E 142/142 (desktop-1280 + mobile-390), tsc/build clean, i18n audit PASS.
> - ★ "All 22 business contexts DocOnly" is stale: cases/orders (M06), files (M07),
>   production/tasks/QC/rework (M08/M15), notes (M14), studio measurements (M10),
>   chart/treatment (M12), preflight (M11), ops overview (M17), error localization (M18)
>   are Implemented+Verified (see `docs/product/capability-map.md` for the per-leaf map).
> - ★ Table rows "Tenant infra … NO auth/membership yet", "audit WRITES absent",
>   "zero business endpoints" are stale (M04 identity/governance + audit writes green).
> - Still Missing: dispatch,
>   portal, notifications, reports/exports, AI provider (Blocked). Still DocOnly:
>   workflow definitions, design approvals, checklists-per-product, equipment, procurement.
>   Finance is Partial since FIN-1 (2026-10-21): invoices/payments live, credit/refund/tax open.
>   Inventory is Partial since INV-1 (2026-10-21): ledger/reserve/consume/waste/adjust live,
>   procurement/valuation-automation open.
> - Old hygiene AUD-002/AUD-003 closed this turn (dead `Stat`/`Toasts`/`useToasts`
>   removed, per-page `run()` unified into `useMutation`); AUD-005 recorded as
>   service-enforced-by-design (owner fresh-row check, no expressible perm policy);
>   AUD-006 accepted as low-risk (service validates `SetBranchRequest`).
> - Verdict below ("Working lab software: 0%") is superseded: order→production→QC→rework
>   now runs end-to-end on real data; bill-to-cash and procure-to-stock remain 0%.

Method: repo tree + `src/**/*.cs` behavior grep (zero business entities found) + executed suite
(build 0/0, tests 57/57) + full re-read of M01/M02 docs. States: **Verified** (built+green) ·
**Partial** (exists but business-incomplete) · **DocOnly** (specified, no code) · **Missing** (neither) ·
**Blocked** (needs prior decision/provider).

## What is real today
| Capability | State | Evidence |
|---|---|---|
| Solution/projects/layers/DI/config/validation/Serilog/OTel/health/problem+json/OpenAPI | Verified | build 0/0; faster-than-docs: arch test enforces layers |
| EF→SQL2019 (compat150, migrations, rowversion races, tenant filter fail-closed) | Verified | EfMigrationTests green; `platform.*` tables exist |
| Outbox+relay+inbox-dedupe mechanics, jobs with retry/DL, idempotent enqueues | Verified | OutboxTests/JobTests green incl. crash-analogs |
| Byte store + traversal/type/size/tenant-prefix rules | Partial | FileStoreTests green; scan gate + grants + retention MISSING |
| Tenant infra (AsyncLocal scope, filters, blind-404 contract) | Partial | filter tests green; NO auth/membership yet → scope unset in prod paths |
| Error contract + correlation + audit-table shape | Partial | ProblemFactoryTests + 404 test green; audit WRITES absent |
| API surface: info/health/openapi | Partial | ApiContractTests green; zero business endpoints |
| All 22 business contexts (cases→finance→shipping→QC→…) | DocOnly | M01 specs only; grep proves no entities/use-cases |
| Event catalogue rows beyond core flows (G-01) | DocOnly→Missing rows | domain-events + ADR-0010 process defined |
| Scanner/AV, mail/SMS, carrier, payment, AI provider, vault, CI/remote | Blocked/Missing | fail-closed defaults documented; no credentials |
| Backup/restore drills, threat model, load evidence | Missing | scheduled M23–M25, never claimed |

## Needs never captured before (added this round)
Exit-handover flow (S4), deactivation-with-open-orders guard (S5/REQ-CRM-04), per-line cancel with
compensation (REQ-CSE-06), due-date-as-revision (REQ-CSE-07), duplicate-suspicion (REQ-CSE-03),
quote lifecycle (P4), estimate-vs-actual tracking (REQ-WKF-07), clinic scorecard (REQ-CRM-03),
material costing method (REQ-INV-07), credit limits/aging/dunning (REQ-FIN-03), partial shipment
policy (REQ-SHP-04), calibration regimes (REQ-EQP-03), KPI formulas (reporting-catalog),
threat-regression list (SEC), API operation catalogue, data dictionary, acceptance matrix.

## Assumption-based decisions needing validation (were treated as settled shapes)
- A-clinical: exact prescription option sets, shade systems in use, plausibility rules (OQ-B02, OQ-S1/S2).
- A-commercial: overpayment default, credit limits, ship-before-bill terms, remake/warranty splits,
  discount thresholds (OQ-B03, OQ-B04, OQ-S4).
- A-operational: first-customer profile (single lab vs network → OQ-B01), shift/overtime model,
  per-org sequence formats (OQ-02), retention periods (ADR-0018).
None of these bent code yet (M03 is domain-agnostic) — that is precisely why this audit precedes M04.

## Flows without an integrated path (all DocOnly)
F2 change loop, F3 rework loop, F4 remake branch, F5 procure-to-stock, F6 breakdown, F8 complaint —
plus portal blindness end-to-end and bill-to-cash. Each needs its slice PLUS cross-slice tests (S1–S10).

## Verdict
Foundation: genuinely done and proven. Product: comprehensively specified as of this round, with
validation gates attached. Working lab software: 0% — stated plainly. The roadmap below sequences
value, not module numbers.
