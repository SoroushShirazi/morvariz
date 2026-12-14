# UAT Workflow Closure Matrix (Batch99 — 12 scenarios, no alternative scenarios invented)

| ID | Verdict | Type | Actor | Env | Evidence | Limitation |
|---|---|---|---|---|---|---|
| UAT-01 clinic→prescription | Passed (automated + browser E2E) | integration + real E2E batch97 4/4 | clinic user/staff | Test_E2E `:5299` | case Submitted + events + invite-accept | file attach via separate portal spec; clinical judgment HUMAN |
| UAT-02 intake | Partially verified | automated (accept path live) + HUMAN (missing-info judgment) | intake | Test_E2E | batch97 accept; guards in 559 | clarification judgment human |
| UAT-03 design | Partially verified | source + mocked Studio + HUMAN | designer | Test | mocked 97; GPU equivalence open | hands-on design HUMAN |
| UAT-04 handoff | Partially verified | automated (genealogy) + HUMAN (confirm) | reviewer | Test | ProductGenealogyTests | duplicate/stale live-covered in mocked |
| UAT-05 production | Partially verified | automated (traveler tests) | operator | Test | ManufacturingService tests | never machine activation |
| UAT-06 QC | Partially verified | automated (template stamping) + HUMAN (tolerances) | inspector | Test | mocked QC | tolerances human |
| UAT-07 rework | Partially verified | unit + integration NCR | prod/QC | Test | transition tests | approval judgment human |
| UAT-08 material | Partially verified | automated receipts + LIVE supplier approval (PILOT98) | inventory | Test/Test_E2E | SupplyChainTests + dataset | physical counts human |
| UAT-09 shipment | Passed (browser E2E) | real billing-journey 2/2 | shipper | Test_E2E | proof of delivery + PDF | delivery event semantics as coded |
| UAT-10 finance | Passed (browser E2E) | real billing-journey 2/2 | finance | Test_E2E | sums + PDF; no live billing | — |
| UAT-11 branches | Passed (browser E2E) | real batch97 E2E-10 4/4 | scoped users | Test_E2E | blind 403/404 | — |
| UAT-12 API/SaaS | Passed (browser E2E) | real saas 2/2 + partner specs | partner/sandbox | Test_E2E | provision/suspend/reactivate/export | live dispatch absent by design |

Statuses are not interchangeable: nothing marked human-approved.
