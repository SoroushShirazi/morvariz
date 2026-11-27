# Batch86 — Feature Completion Matrix

| ID | Capability | Status | Evidence |
|---|---|---|---|
| MX-01 | Connector registry (CRUD, versions, capabilities) | ✅ Implemented + verified | 12 backend facts; mocked + real UI |
| MX-02 | Config validation (whitelist, anti-secret) | ✅ Implemented + verified | 14 unit facts |
| MX-03 | Capability-gated operations | ✅ Implemented + verified | invalid-op + disabled tests |
| MX-04 | Test connection with recorded evidence | ✅ Implemented + verified | last-success stamps; real E2E |
| MX-05 | Export packages (pinned version + manifest) | ✅ Implemented + verified | hash/revision/manifest tests; real E2E |
| MX-06 | Import validation (5 server facts) | ✅ Implemented + verified | passed/failed/linked/deleted tests |
| MX-07 | Job lifecycle + idempotency + retry | ✅ Implemented + verified | same-key, attempt-count, no-dup tests |
| MX-08 | Status query without job creation | ✅ Implemented + verified | live-status endpoint + UI |
| MX-09 | Monitor over recorded evidence only | ✅ Implemented + verified | counts labeled; real E2E |
| MX-10 | Tenant isolation + anon/auth matrix | ✅ Implemented + verified | 404/401/403 tests |
| MX-11 | Secret hygiene (no echo, no storage) | ✅ Implemented + verified | redaction tests |
| MX-12 | Honest format matrix | ✅ Implemented + verified | unit-tested table; no exports invented |
| MX-13 | CAD/CAM API · DICOM · ISO · live telemetry · webhooks | ⏭ Blocked / refused (reasons recorded) | dependency register |
| MX-14 | i18n EN/FA/AR/DE + RTL/LTR | ✅ EN verified, structure ×4 | mocked + real EN |

Legend: ✅ done+green · ⏭ consciously not built (reason recorded).
