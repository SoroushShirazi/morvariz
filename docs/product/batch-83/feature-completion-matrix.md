# Batch83 — Feature Completion Matrix

| ID | Capability | Status | Evidence |
|---|---|---|---|
| OPS-01 | Per-case operations overview | ✅ Implemented + verified | 7 HTTP facts; mocked section; real CaseDetail render |
| OPS-02 | Derived stage/blockers/actions | ✅ Implemented + verified | contract doc; cancel→attention transition tested |
| OPS-03 | Handoffs section in Case360 | ✅ Implemented + verified | mocked list+cancel; real list render |
| OPS-04 | Team queues (incoming/rework) | ✅ Implemented + verified | HTTP totals; mocked bucket UI + deep links; real incoming bucket |
| OPS-05 | Metrics endpoint | ✅ Implemented + verified | HTTP counts; documented units |
| OPS-06 | Portal visibility | ⏭ Contract only (no code) | boundary audit; no endpoint touched |
| OPS-07 | Global search | ⏭ Unchanged (federated) | palette audit; no new endpoint |
| OPS-08 | Notifications | ⏭ None new | existing coverage stands |
| OPS-09 | i18n EN/FA/AR/DE | ✅ Implemented (EN verified) | mocked + real EN; FA structure matches |
| OPS-10 | Concurrency/idempotency | ✅ Reused, not re-tested | zero writes in overview; actions navigate to owning paths |

Legend: ✅ done+green · ⏭ consciously not built (reason recorded).
