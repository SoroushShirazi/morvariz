# Phase 35 — Screenshot evidence

Captured from the running application with real API/database data on
`DentalLabOs_Test_Mp33_E2E`. No mocked responses. Owner and independent reviewer
roles. Synthetic test records only.

| # | File | Route | Viewport | Locale | Scenario |
|---|---|---|---|---|---|
| 1 | `quality-center-en.png` | `/org/{orgId}/quality-center` | 1280×800 | en | Quality Center entrance |
| 2 | `quality-release-blocked-en.png` | same, Product release | 1280×800 | en | Release blocked because final inspection awaits review |
| 3 | `quality-inspection-review-en.png` | same, Inspection review | 1280×800 | en | Pending inspection selected with review note |
| 4 | `quality-release-approved-en.png` | same, Product release | 1280×800 | en | Release requested and approved; history visible |
| 5 | `quality-release-tablet-en.png` | same, Product release | 834×1112 | en | Tablet release workspace |
| 6 | `quality-inspection-review-fa.png` | same, Inspection review | 1280×900 | fa (RTL) | Persian review surface |
| 7 | `quality-inspection-workspace-en.png` | same, Inspection execution | 1280×800 | en | Released numeric criterion, recorded observation and conforming status |
| 8 | `quality-capa-effectiveness-en.png` | same, Nonconformances → CAPA | 1280×800 | en | Independent reviewer records an Effective evaluation and review history; action then closable |

File timestamps: 2026-11-09 21:32–21:33 local (latest run; screenshot 8 at
21:33).

## What the evidence proves

- The review queue is loaded from real `QualityInspections` marked PendingReview.
- Release readiness reads real Case, Production, Inspection, NCR, Hold and CAPA
  facts and explains each blocked check.
- Inspection approval changes readiness; release request/approval is explicit.
- The release record is persisted and displayed with its decision.
- Tablet and RTL layouts render the same APIs.
- A numeric criterion with a named test-fixture source is displayed from the
  pinned released plan; recording 5 mm yields a conforming evaluation.
- A verified CAPA is reviewed by a third member in the UI; the Effective result
  and its history are persisted, and closing is enabled only after that review.

## Criteria fixture

The numeric limits shown in `quality-inspection-workspace-en.png` come from a
clearly labelled test fixture (`TEST FIXTURE — not a laboratory requirement`).
They are not presented as real dental acceptance criteria.

## Not captured

- CAPA follow-up/reopen linkage after an Ineffective review (not implemented).
- Sampling/instrument-calibration screens (not implemented).
- Supplier/complaint/audit/risk screens (not implemented).
- Multiple-hold release UI (covered by integration tests).
- A failed inspection/reinspection history screen (not added in this slice).
