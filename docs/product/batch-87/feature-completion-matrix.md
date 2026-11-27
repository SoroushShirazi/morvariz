# Batch87 — Feature Completion Matrix

| ID | Capability | Status | Evidence |
|---|---|---|---|
| QG-01 | Full-chain genealogy with gaps marked | ✅ Implemented + verified | 15 backend facts; mocked + real E2E |
| QG-02 | Lot/equipment impact over proven links | ✅ Implemented + verified | impact tests; notes asserted |
| QT-01 | Versioned inspection templates + lifecycle | ✅ Implemented + verified | revision-preservation tests |
| QT-02 | Inspection template stamping (current-revision only) | ✅ Implemented + verified | stamp/conflict tests |
| QN-01 | Grounded NCRs + guarded linear lifecycle | ✅ Implemented + verified | transition/guard tests |
| QN-02 | Idempotent NCR create | ✅ Implemented + verified | replay test |
| QI-01 | Investigation (findings vs confirmed cause) | ✅ Implemented + verified | reviewer-gate tests |
| QC-01 | Corrective actions + SoD verification | ✅ Implemented + verified | second-person tests |
| QH-01 | Explicit holds + release + export gate | ✅ Implemented + verified | gate tests |
| QM-01 | Metrics with stated definitions | ✅ Implemented + verified | definition assertions |
| QS-01 | Security matrix (anon/cross-org/suspend/limited) | ✅ Implemented + verified | 401/404/403 tests |
| QR-01 | No parallel QC/audit systems | ✅ Held | audit: reuse only |
| QD-01 | Preventive action | ⏭ Deferred (would duplicate CA) | rationale doc |
| QR-02 | Technician ranking / targets / compliance % | ⏭ Refused (needs model + approval) | rationale doc |
| QI-02 | i18n EN/FA/AR/DE + RTL/LTR | ✅ EN verified, structure ×4 | mocked + real EN |

Legend: ✅ done+green · ⏭ consciously not built (reason recorded).
