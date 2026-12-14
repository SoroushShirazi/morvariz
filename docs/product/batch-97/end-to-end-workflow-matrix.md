# End-to-End Workflow Matrix (Batch97 — executed vs traced)

| ID | Workflow | Method | Result |
|---|---|---|---|
| E2E-01 | Clinic onboarding → first order | EXECUTED `e2e/batch97.spec.ts` (clinic+contact+dentist+invite+accept+item+case+submit+events) | Submitted + events persisted; cross-checks ok |
| E2E-02 | Prescription → digital design | TRACED: portal.spec (order wizard) + dental-chart real 2/2 + Studio mocked | Endpoints+tests green; full hands-on design pass not executed (no GPU assertion) |
| E2E-03 | Design → production | TRACED: handoff specs (real, historical) + JobPack mocked | Same-version retention covered by `ProductGenealogyTests` |
| E2E-04 | Production → quality | TRACED: `QualityInspections` integration + mocked workbench | Template-revision stamping covered |
| E2E-05 | Failure → rework → reinspection | TRACED: `NonconformanceTransitionTests` (unit) + integration NCR | SoD + reinspection linkage covered |
| E2E-06 | Material genealogy | TRACED: `SupplyChainTests` (LOT-ES + Short) + traceability analytics | Lot-preserving transfers covered |
| E2E-07 | Delivery | EXECUTED: billing-journey 2/2 (case→cash→proof of delivery + PDF) | Green on isolated stack |
| E2E-08 | Multi-branch ops | TRACED: `EnterprisePlatformTests` + enterprise real spec (historical) | Branch-scoped assignment covered |
| E2E-09 | Supplier → procurement → receipt | TRACED: `SupplyChainTests` 6/6 | Match-only receipts covered |
| E2E-10 | Tenant isolation A/B | EXECUTED `e2e/batch97.spec.ts` (clinic+tenant+entitlements denied 403/404) + backend cross-org tests | Blind denials verified live |
| E2E-11 | Partner integration | EXECUTED: partner real spec (historical) + `PartnerPlatformTests` 8/8 this batch (backend suite) | Scopes/auth/revocation covered; live dispatch correctly absent |
| E2E-12 | SaaS lifecycle | EXECUTED: saas.spec 2/2 (provision→revise→usage→suspend→reactivate→export→UI) | Green on isolated stack |

Synthetic data only (`e2e-*`, `b97-*`, run-tagged). No workflow was marked complete from source tracing alone.
