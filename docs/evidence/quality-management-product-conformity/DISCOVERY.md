# Phase 35 — Discovery and existing QMS audit

Date: 2026-11-09. Repository: `release/dentallab-os-1.1.0`, HEAD
`b6277ad4bd42c2a0227484e34adb72b1b84041f8`. All Phase 32/33/34 work remains
uncommitted and was preserved.

## Database baseline before Phase 35

- `DentalLabOs_Test_Mp26`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Test_Mp33_E2E`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.

## Existing QMS inventory (verified)

| Capability | Actual implementation | State |
|---|---|---|
| Inspection templates | `QualityTemplate` + `QualityTemplateRevision` (`quality` schema), checklist JSON, versioned; Draft → InReview → Approved → Released → Superseded/Archived | Implemented, versioned, approval-controlled |
| Inspections | `QualityInspection` in `cases` schema with case/task target, Pass/Fail verdict, reason, pinned template/revision, inspector, timestamp | Implemented, append-only, **no review state before Phase 35** |
| Per-item observations | `InspectionObservation` with item, observed value, unit, reference, Pass/Fail/Info result, evidence asset | Implemented, append-only |
| NCR | `Nonconformance` grounded in a failed inspection; case/task/operation/equipment/material references; title, description, category, evidence, owner, rework link, idempotency key | Implemented, linear lifecycle |
| Investigation | `QualityInvestigation` with findings, cause, cause status (Unknown/Possible/Confirmed), reviewer | Implemented |
| CAPA-like actions | `CorrectiveAction` with responsible member, due date, completion, verification, closure; separation of duties on verification | Implemented but limited |
| Quality holds | `QualityHold` scopes Case, Task, Asset, Shipment, InventoryLot; activation/release with `quality.override` | Implemented |
| Genealogy/impact | `ProductGenealogyService` for case/lot/equipment impact | Implemented |
| Quality metrics | `QualityMetricsService` with explicit basis/exclusions | Implemented |
| Quality Center UI | `/org/{orgId}/quality-center` with genealogy, NCR, templates, holds, metrics, impact | Implemented |
| Quality intelligence | Pattern/insight services and review queue | Implemented separately; not changed by Phase 35 |

## Confirmed gaps addressed in this slice

1. Inspection results had no review/approval state; a recorded Pass could be
   mistaken for an approved result.
2. No product release record or release-readiness evaluation. Case completion,
   shipment dispatch and quality release were not separated.
3. No explicit final-inspection prerequisite, NCR/CAPA prerequisite, multi-hold
   gate or release restriction history.
4. Releases could not be restricted after approval without deleting history.
5. Existing templates had checklist/evidence items only; no typed criteria,
   units or server-side measurement evaluation.
6. No inspection execution workspace connecting a released plan to recorded
   characteristic results.

## Remaining gaps after this slice

- Sampling plans/AQL, sample identity and instrument calibration linkage.
- Customer-specific criteria conflict resolution and an approved-source document
  workflow.
- Supplier quality, complaints/returns, audits, risk and deviation workflows.
- CAPA follow-up/reopen and recurrence; the Phase 35 CAPA slice now implements
  independent effectiveness review, history and release gating.
- Source approval for criteria and customer-specific requirements.
- Supplier quality management, complaints/returns, audits, risk assessments,
  deviations/concessions and complete disposition workflow.
- Typed numeric/categorical criteria are now implemented; sampling, instrument
  linkage and approved-source documents are still missing.
- CAPA follow-up/reopen and recurrence analysis beyond the recorded independent
  effectiveness review and verification/closure.
- Inspection review on historical rows is `PendingReview` until acted on; no
  automatic backfill approval was invented.
- No event/outbox publication for Phase 35 transitions and no notification
  expansion.
- No automated concurrency suite or accessibility audit.

## Reuse decisions

- Reused `QualityInspection`, `InspectionObservation`, `QualityTemplate`,
  `Nonconformance`, `QualityInvestigation`, `CorrectiveAction` and `QualityHold`.
- Did not create a second inspection, NCR, CAPA or hold model.
- Added only `InspectionReviewStatus` fields to `QualityInspection` and a new
  `QualityRelease` quality record.

## Baseline tests

- Unit: 435 passed.
- Integration: 718 passed.
- Architecture: 10 passed.
- Browser E2E: 5 passed (Phase 33 and 34).
- Targeted quality baseline: `QualityIntelligenceTests` 3 passed,
  `QualityStatisticsTests` 6 passed.
