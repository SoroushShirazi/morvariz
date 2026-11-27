# Phase 33 — Screenshot evidence

Captured from the running application with real API/database data on the
isolated `DentalLabOs_Test_Mp33_E2E` database. User: organization owner (all
permissions). No mocked responses. No real customer data.

| # | File | Route | Viewport | Locale | Scenario |
|---|---|---|---|---|---|
| 1 | `inventory-overview-en.png` | `/org/{id}/inventory-center` | 1280×800 | en | Overview before data |
| 2 | `inventory-catalog-create-en.png` | `?tab=catalog` | 1280×800 | en | Create lot-tracked material with required inspection |
| 3 | `inventory-catalog-en.png` | `?tab=catalog` | 1280×800 | en | Created material in catalog |
| 4 | `inventory-unit-conversion-en.png` | `?tab=catalog` | 1280×800 | en | Explicit 1 box = 100 pc conversion |
| 5 | `inventory-receiving-en.png` | `?tab=receiving` | 1280×800 | en | Receive form with unit, lots, expiry, reference |
| 6 | `inventory-receipt-posted-en.png` | `?tab=receiving` | 1280×800 | en | Posted receipt; lot awaiting inspection |
| 7 | `inventory-lot-awaiting-inspection-en.png` | `?tab=lots` | 1280×800 | en | Ineligible lot before quality acceptance |
| 8 | `inventory-lot-detail-en.png` | `?tab=lots` | 1280×800 | en | Accepted lot, 200 pc on-hand, locations |
| 9 | `inventory-issue-reservation-en.png` | `?tab=issues` | 1280×800 | en | Issue against an active reservation |
| 10 | `inventory-issued-en.png` | `?tab=issues` | 1280×800 | en | Physical issue recorded (not consumption) |
| 11 | `inventory-consumption-en.png` | `?tab=issues` | 1280×800 | en | Authorized manual actual consumption |
| 12 | `inventory-return-waste-en.png` | `?tab=issues` | 1280×800 | en | Return + waste reconcile the issue to closed |
| 13 | `inventory-forward-trace-en.png` | `?tab=lots` | 1280×800 | en | Forward trace and completeness notes |
| 14 | `inventory-backward-trace-en.png` | `?tab=lots` | 1280×800 | en | Backward trace to receipt/provenance |
| 15 | `inventory-quality-quarantine-en.png` | `?tab=lots` | 1280×800 | en | Quarantine creates quality hold |
| 16 | `inventory-quality-release-en.png` | `?tab=lots` | 1280×800 | en | Quality hold released, lot accepted again |
| 17 | `inventory-recall-impact-en.png` | `?tab=lots` | 1280×800 | en | Impact quantities, cases/tasks, warnings |
| 18 | `inventory-overview-populated-en.png` | `?tab=overview` | 1280×800 | en | Overview after full lifecycle |
| 19 | `inventory-tablet-receiving-en.png` | `?tab=receiving` | 834×1112 | en | Tablet receiving workspace |
| 20 | `inventory-tablet-issue-en.png` | `?tab=issues` | 834×1112 | en | Tablet issue workspace |
| 21 | `inventory-catalog-fa.png` | `?tab=catalog` | 1280×900 | fa (RTL) | Persian catalog |
| 22 | `inventory-lot-detail-fa.png` | `?tab=lots` | 1280×900 | fa (RTL) | Persian lot detail |
| 23 | `inventory-count-create-en.png` | `?tab=counts` | 1280×800 | en | Create a location cycle count |
| 24 | `inventory-count-variance-en.png` | `?tab=counts` | 1280×800 | en | Counted line with -2 variance in review |
| 25 | `inventory-count-completed-en.png` | `?tab=counts` | 1280×800 | en | Approved count; Adjust posted |
| 26 | `inventory-disposal-en.png` | `?tab=lots` | 1280×800 | en | Authorized partial lot disposal + disposal record |

Timestamps (UTC, from file metadata; lifecycle and cycle-count E2E runs on 2026-11-09):

```
inventory-overview-en.png                    17:32:48
inventory-catalog-create-en.png              17:32:49
inventory-catalog-en.png                     17:32:50
inventory-unit-conversion-en.png             17:32:50
inventory-receiving-en.png                   17:32:51
inventory-receipt-posted-en.png              17:32:52
inventory-lot-awaiting-inspection-en.png     17:32:53
inventory-lot-detail-en.png                  17:32:53
inventory-issue-reservation-en.png           17:32:54
inventory-issued-en.png                      17:32:55
inventory-consumption-en.png                 17:32:55
inventory-return-waste-en.png                17:32:56
inventory-forward-trace-en.png               17:32:57
inventory-backward-trace-en.png              17:32:58
inventory-disposal-en.png                    17:32:58
inventory-quality-quarantine-en.png          17:32:59
inventory-quality-release-en.png             17:33:00
inventory-recall-impact-en.png               17:33:00
inventory-overview-populated-en.png          17:33:01
inventory-tablet-receiving-en.png            17:33:02
inventory-tablet-issue-en.png                17:33:03
inventory-catalog-fa.png                     17:33:05
inventory-lot-detail-fa.png                  17:33:05
inventory-count-create-en.png                17:33:19
inventory-count-variance-en.png              17:33:20
inventory-count-completed-en.png             17:33:20
```

## What the evidence proves

- The UI uses real persisted data and real server-derived quantities.
- The conversion 2 box → 200 pc is visible as base stock.
- Inspection blocks issue until acceptance.
- Reservation fulfillment and physical issue are distinct from actual
  consumption.
- Return and waste reconcile custody to zero.
- Trace and impact views expose unknown links instead of inventing them.
- Quality quarantine and release use separate authority.
- Persian RTL and tablet layouts render the same workflows.
- The cycle-count screenshots show a real snapshot at 10 pc, a counted 8 pc
  with -2 variance, and the completed count whose approved variance produced an
  `Adjust` movement; the balance endpoint returns 8 pc afterward.
- The disposal screenshot shows a partial disposal with a reason and process
  reference, plus the recorded disposal row; the underlying effect is a
  negative `Waste` movement, not a status-only edit.

## Not captured (not implemented)

Goods-receipt documents, put-away, picking tasks, transfer lifecycle,
replenishment, disposal, recall case workflow, scanning hardware,
environmental monitoring, documents/certificates per lot. Cycle count is
captured; multi-counter planning and zero-stock count lines are not.
