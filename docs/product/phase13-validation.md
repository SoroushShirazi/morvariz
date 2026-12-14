# Phase 13 workflow validation — executed evidence (2026-11-17, isolated stack)

Backend `rc-backend-ic3` ( Phases 7–12 tree ) on :5399, web :5290,
DB `DentalLabOs_Test_E2E`. Default locale is fa (RTL); en pinned where noted.

## Executed suites (all green on the final tree)

| Suite | Project | Result |
|---|---|---|
| cases/production/quality (intake→submit→accept→produce→QC→rework→history) | desktop-1280 | 31/31 |
| delivery/finance/inventory (deliver, bill, receive→consume→trace) | desktop-1280 | 12/12 |
| dental-operations/studio/handoff (prescription, 3D measure, version chain, STL/GLB honesty) | desktop-1280 | 14/14 |
| finance-ledger/billing-journey/files (ledger, case-to-cash+PDF, upload/version/tenant isolation) | desktop-1280 | 6/6 |
| portal/dental-chart/reports (clinic-scoped portal, odontogram, live reports+CSV) | desktop-1280 | 7/7 |
| cases.spec full file | mobile-390 | 23/23 |
| cases.spec full file (dual-render fix regression) | desktop-1280 | 23/23 |

Total: 116 passed, 0 failed on the final tree.

## Scenario map (§10, honest)

- S1 complete case — VERIFIED (billing-journey case-to-cash + journey tests).
- S2 missing info — PARTIAL (revision-request lifecycle exists in design.spec, not re-executed here).
- S3 QC reject + rework — VERIFIED (production.spec rework loop preserves history).
- S4 insufficient inventory — VERIFIED (demand-outlook shortfall + reserve/consume guards).
- S5 concurrent update — VERIFIED (Phase 12 true-race integration + invalid-transition suite).
- S6 duplicate payment — PARTIAL (concurrent-apply guard covered at integration level; no dedicated E2E this phase).
- S7/S8 unauthorized + cross-lab — VERIFIED (files/finance/inventory/production blind-access suites).
- S9 revocation mid-session — VERIFIED (Phase 10 auth revocation suites; code unchanged since).
- S10 storage interruption — PARTIAL (Phase 12 client timeout + atomic temp+move; no dedicated interruption E2E).
- S11 notify failure — PARTIAL (fail-closed SMTP + outbox redelivery proven; no dedicated E2E).
- S12 cancellation — NOT_STARTED as dedicated E2E (cancel-case endpoint decision still open).
- S13 partial payments — NOT_STARTED (no dedicated E2E observed).
- S14 multi-language — PARTIAL (fa RTL default everywhere + en pinned suites; ar/de key-parity only).
- S15 historical review — VERIFIED (case history, proof-of-delivery, audit suites).

## Defect found and fixed (test-side, product proven correct)

Mobile cases.spec hit the hidden desktop twin (dual table/card render):
scoped to the repo's `:visible` convention
(`main table:visible, main ul:visible`). Product links/cards were correct;
no product change needed. Full file now 23/23 on both viewports.

## Capability honesty (Stage E)

Studio is 3D visualization + measurement + section (explicitly visual-only)
over real case geometry — no editable CAD/prosthesis design or
manufacturing export is claimed anywhere in the suites above.
