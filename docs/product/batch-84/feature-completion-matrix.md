# Batch84 — Feature Completion Matrix

| ID | Capability | Status | Evidence |
|---|---|---|---|
| RX-01 | Dental prescription fields (shade system, implant refs, group/role) | ✅ Implemented + verified | 9 backend facts; real intake + display |
| RX-02 | Numbering system stored explicitly | ✅ Implemented + verified | M77 backfill FDI; chart shows stored value |
| RX-03 | Prescription revision traceability + handoff pin | ✅ Implemented + verified | revise→re-approve→pin test; 422/404 guards |
| RX-04 | Portal implant/shade-system intake | ✅ Implemented + verified | real dentist order E2E; API validation |
| RX-05 | Material identity + declared expiry | ✅ Implemented + verified | create/update/receive/reserve/consume chain test |
| RX-06 | Manufacturing operations traveler | ✅ Implemented + verified | lifecycle + scope tests; mocked + real UI |
| RX-07 | Inspection observations + evidence | ✅ Implemented + verified | validation/evidence/suspend tests; UI list+add |
| RX-08 | Equipment calibration records | ✅ Implemented + verified | record/future-date tests; UI display+form |
| RX-09 | Studio tooth context | ✅ Implemented + verified | FDI validation test; real canvas E2E |
| RX-10 | Chart new-field display | ✅ Implemented + verified | treatment rows + tooth panel + portal list |
| RX-11 | CAD/CAM · DICOM · vendors · QR · AI | ⏭ Investigated, not built | blocker docs; no fake adapters |
| RX-12 | Catalog taxonomy · templates · CAPA | ⏭ Deferred (human decision) | rationale docs |
| RX-13 | i18n EN/FA/AR/DE | ✅ EN verified, structure ×4 | mocked + real EN |
| RX-14 | No parallel systems / no invented rules | ✅ Held | audit: zero duplicate entities |

Legend: ✅ done+green · ⏭ consciously not built (reason recorded).
