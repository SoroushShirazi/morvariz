# Batch73 — Release Readiness (reconciled Batch58–73)

No production/pilot readiness is claimed. "Green" below means technically
verified in this batch's evidence; human sign-off is a separate, explicitly
unperformed step.

## Blocker register
| ID | Since | Status | Evidence |
|---|---|---|---|
| Full E2E gate on canonical ports | B63 | **MITIGATED (new path)** — isolated stack + dedicated DB + env ports + run tags; 85 real tests green on exact tree. Canonical `:5173` still foreign; canonical gate still not run. | test-results.md, test-isolation-design.md |
| E2E fixture cleanup | B63 | **CONTAINED, not solved** — accumulation confined to `DentalLabOs_Test_E2E` with tagged rows; no E2E-scoped reset exists. | test-isolation-design.md |
| Kestrel standalone 401 (Batch58 instance) | B58 | **UNCHANGED (historical)** — undetermined for that instance; current-tree repro proves the mechanism is by-design and the bound path 200s. No defect → no fix. | kestrel-investigation.md |
| QC-fail-without-rework DQ check | B72 | Open (no bounded endpoint; N+1). | B72 verification-log |
| Multi-instance behavior | ever | **NOT PROVEN** — dual relay/runner overlap proven at Task.WhenAll level only; no multi-node fault injection. | worker-reliability.md |
| Sustained load / production-sized data | ever | **NOT MEASURED** — single-run localhost timings only. | performance-baseline.md |
| Portal note/QC field-absence proofs | B73 | Partial — architecture-separated contracts; no field-by-field absence tests for staff notes/QC in portal payloads, nor export field-absence. | security-regression.md |
| Mobile-390 project | B73 | Not run this batch (desktop-1280 only). | test-results.md |

## Closed / retired by Batch73
- "No browser E2E against current tree" — retired: 85 real tests green.
- "Batch72 query params lack cross-org proof" — closed: 403/blind proofs added.
- "ProblemFactory 401/403/429 unproven" — closed: theory extended to 9 codes.
- "Unknown routes shape" — closed: 404 problem+json test added.
- "No perf numbers since Batch54" — closed: baseline re-measured + extended.
- "No dual-instance worker proof" — narrowed: single-owner + exactly-once job
  proven; at-least-once execution documented as contract.

## Sign-off distinction
Technical completion (this batch): mechanisms built, evidence recorded,
regressions fixed, suites green. Human sign-off (NOT done): release decision,
pilot approval, clinical validation, production provisioning, monitoring/SLA
commitments — none claimed, none implied by test counts.
