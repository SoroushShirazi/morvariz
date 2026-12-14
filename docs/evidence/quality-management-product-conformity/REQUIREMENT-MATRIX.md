# Phase 35 — Requirement-to-code-to-test matrix

| Requirement | Status | Code | Test / evidence |
|---|---|---|---|
| Reuse authoritative inspection model | Implemented | `QualityInspection`, `ProductionService`, `QualityObservationService` | Existing quality/integration suites |
| Separate result from review/approval | Implemented | `InspectionReviewStatus`, `InspectionReviewService` | `QualityReleaseTests` (8), E2E review |
| Versioned inspection plan pinned to inspection | Implemented | `QualityTemplateRevision`, `TemplateItem`, pinned fields | Existing template tests, criteria test |
| Typed characteristics and explicit units | Implemented | `TemplateItem`, `InspectionCriteriaPolicy` | `InspectionCriteriaPolicyTests`, numeric integration |
| Numeric boundary evaluation | Implemented | `InspectionCriteriaPolicy` | boundary/out-of-range tests |
| Categorical allowed values | Implemented | `InspectionCriteriaPolicy`, template parser | categorical unit test |
| Missing result is not passing | Implemented | criteria evaluator + review | missing-result unit/integration |
| Evidence requirement | Implemented | `InspectionReviewService`, observation evidence | pinned evidence test |
| Inspector identity and authorization | Implemented | `ProductionService.RecordInspectionAsync`, permissions | existing auth tests |
| Review/approval/rejection workflow | Implemented | `InspectionReviewService`, Quality Center | E2E, integration |
| Real inspection execution workspace | Implemented | `InspectionWorkspaceService`, `QualityInspectionExecution.tsx` | E2E criteria workspace |
| Mandatory audit/case history | Implemented | `IAuditWriter`, `ICaseHistoryStore` | service tests / API exercises |
| Tenant/branch security | Implemented | service checks, `QualityEndpoints` | tenant/permission tests |
| Quality hold integration | Implemented (existing) | `QualityHoldService`, release readiness | Phase 34 tests, Phase 35 hold tests |
| Product quality release | Implemented | `QualityReleaseService`, `QualityRelease` | 8 integration tests, E2E |
| Release revalidation/concurrency | Implemented | pending state + row versions + re-evaluate | hold/recheck test |
| Release restriction history | Implemented | `QualityReleaseStatus.Restricted` | restriction test |
| NCR lifecycle | Reused, partial | `NonconformanceService` | existing genealogy suite |
| CAPA verification | Reused | `InvestigationService` | existing segregation tests |
| CAPA effectiveness review | Implemented | `CapaEffectivenessReview`, `InvestigationService`, `QualityReleaseService` | `QualityReleaseTests`, E2E CAPA |
| CAPA reviewer independence | Implemented | reviewer ≠ responsible and reviewer ≠ implementation verifier | integration + E2E 403 test |
| CAPA close gating | Implemented | `CloseActionAsync` requires latest Effective review | integration close-gating assertions |
| CAPA effectiveness history | Implemented | append-only `quality.CapaEffectivenessReviews` | history count assertion |
| CAPA release dependency | Implemented | `capa-effectiveness` readiness check | blocked/pass readiness assertions |
| CAPA follow-up/reopen and recurrence analytics | **Not implemented** | — | — |
| Supplier quality | **Not implemented** | — | — |
| Complaints/returns | **Not implemented** | — | — |
| Quality audits/findings | **Not implemented** | — | — |
| Quality risk | **Not implemented** | — | — |
| Deviation/concession/disposition | **Not implemented** | — | — |
| Sampling/sample identity/instrument calibration | **Not implemented** | — | — |
| Event/outbox integration | **Not implemented** | — | — |
| Notification expansion | **Not implemented** | — | — |
| Material-lot/equipment release traversal | **Not implemented** | — | — |
| Shipment dispatch gating | **Not implemented** | — | — |
| Concurrency/performance/a11y automation | **Partial/absent** | — | row-version only; no load/axe suite |

## Explicit non-claims

- Numeric test limits are fixtures, not dental acceptance criteria.
- Criteria `source` is caller-supplied; the platform does not verify certificate
  or regulatory status.
- A release does not complete a Case or dispatch a shipment.
- A review approval does not release a product.
- CAPA action completion does not imply effectiveness; verification does not
  imply effectiveness.
- An effectiveness result is a reviewer judgement over a user-supplied method
  and window, not a certification or a platform-computed threshold.
- Closing a CAPA requires an Effective review; a closed action without one blocks
  release.
