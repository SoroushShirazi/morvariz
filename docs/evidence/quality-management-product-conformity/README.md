# Phase 35 — Quality Management, Product Conformity & Continuous Improvement

This folder records the implemented Phase 35 slices: criteria-based inspection
review, explicit product quality release and independent CAPA effectiveness
review, built on the existing QMS.

## Delivered

- `InspectionReviewStatus` on `QualityInspection` with reviewer, timestamp, note
  and row version (M112).
- Pending-review queue and `POST /quality/inspections/{id}/review`.
- Pinned-template required-evidence check at approval.
- Typed, sourced inspection criteria: numeric (unit/min/max), categorical
  (allowed values), check, text and document; server-side evaluation with
  inclusive boundaries, unit validation, missing-result blocking and Pass-verdict
  conflict detection.
- Inspection execution workspace with pinned criteria, observation recording and
  live conformance status.
- `QualityRelease` record and M112 `quality.QualityReleases`.
- Release readiness from live Case, ProductionTask, QualityInspection,
  InspectionObservation, Nonconformance, QualityHold, QualityInvestigation and
  CorrectiveAction facts.
- Release request, approval, rejection and post-approval restriction.
- Approval re-evaluates readiness; stale approvals are rejected.
- Independent CAPA effectiveness review (M113): append-only history, user-supplied
  method/window, Effective/PartiallyEffective/Ineffective/Inconclusive, evidence,
  reviewer independence from both the responsible person and the verifier,
  close gating and a `capa-effectiveness` release check.
- Quality Center workspaces for Inspection execution/review, Product release and
  NCR/CAPA actions; four locales, RTL and tablet.
- 8 release/CAPA integration tests, 13 unit policy tests, 8 genuine screenshots.

## Not delivered

- CAPA follow-up/reopen linkage and recurrence-trend analytics.
- Sampling plans/AQL, sample identity and instrument-calibration linkage.
- Supplier quality, complaints/returns, audits, risk, deviation/concession,
  complete disposition.
- Quality events/outbox and notification expansion.
- Material-lot/equipment restriction traversal in release readiness.
- Shipment dispatch gating.
- Concurrency/performance/a11y automation.

## Migration / database

- `M112_QualityReleaseAndReview`, `M113_CapaEffectiveness`.
- `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp33_E2E`: M113.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.

## Tests

- Unit **448 passed**.
- Integration **726 passed**.
- Architecture **10 passed**.
- Browser E2E **9 passed** (Phase 33/34/35).
- Frontend i18n passed; Phase 35 UI type-clean. The current full typecheck/build
  is blocked only by unrelated uncommitted `Landing.tsx` TS18046 errors.

## Acceptance gates

| Gate | Result | Evidence |
|---|---|---|
| A Discovery | PASS | Existing QMS audited; reuse documented |
| B Governance | PARTIAL | Review/release permissions, separation, sourced criteria and CAPA reviewer independence; no approved-source document workflow |
| C Inspection | PARTIAL | Typed criteria, units, evaluation, review, evidence and reinspection history; sampling/instrument linkage absent |
| D Dental product quality | PARTIAL | Configurable criteria, no technical values invented |
| E NCR and holds | PARTIAL | Existing NCR/holds reused; no containment entity |
| F Disposition/deviation | BLOCKED | Not implemented |
| G CAPA | PARTIAL | Effectiveness review, history, close gating and release dependency implemented; follow-up/reopen and recurrence analytics absent |
| H Product release | PARTIAL | Explicit release/restriction and CAPA effectiveness gate; material/equipment prerequisites partial |
| I Integration | PARTIAL | Holds operational; Phase 31/32/33 details blocked/partial |
| J Frontend | PARTIAL | Inspection, release and CAPA workspaces; supplier/complaint/audit workspaces absent |
| K Security | PASS (tested) | Tenant/permission/self-approval/verifier/reviewer tests for new routes |
| L Reliability | PARTIAL | Row versions/idempotent pending reuse; no event/outbox |
| M Testing | PARTIAL | 448/726/10/9; no concurrency/load/a11y suite |
| N Release safety | PASS | Additive M112/M113; isolated DBs only; dev untouched |
| O Evidence | PASS | 8 screenshots, exact commands, limitations |

Phase 35 is **not complete** against the full prompt.
