# Feature 37 — STATUS-MAPPING.md

One authoritative mapping lives in `CaseTrackingProjectionBuilder`
(`src/DentalLab.Application/Portal/CaseTrackingProjection.cs`), covered by
`tests/DentalLab.UnitTests/CaseTrackingProjectionTests.cs` (10 tests). The
frontend only translates stable codes; it never re-implements the rules.

## Internal → customer status

Sources evaluated in this order (first match wins):

| Order | Condition (real source facts) | Customer status (`customerStatus`) |
| --- | --- | --- |
| 1 | Case `Draft` | `Draft` |
| 2 | Case `Rejected` | `Rejected` |
| 3 | Case `Cancelled` | `Cancelled` |
| 4 | Case `Submitted` | `Received` |
| 5 | Case `Completed` + shipment `Delivered` | `Delivered` |
| 6 | Case `Completed` + shipment `HandedOver` | `Dispatched` |
| 7 | Case `Completed` | `ReadyForDispatch` |
| 8 | Case `Accepted` + active `QualityHold` (case or task scope) | `OnHold` |
| 9 | Case `Accepted` + any task `Blocked` | `Paused` |
| 10 | Case `Accepted` + latest inspection Fail / review Rejected / ChangesRequested, or open Rework task | `Rework` |
| 11 | Case `Accepted` + zero non-cancelled tasks | `Preparing` |
| 12 | Case `Accepted` + all non-cancelled tasks Completed + no inspection recorded | `Finishing` |
| 13 | Case `Accepted` + all tasks Completed + latest inspection PendingReview | `QualityReview` |
| 14 | Case `Accepted` + all tasks Completed + latest inspection Approved | `ReadyForDispatch` |
| 15 | Case `Accepted` + any task `InProgress` or started | `InProduction` |
| 16 | Case `Accepted` + published schedule covers active tasks | `Scheduled` |
| 17 | Case `Accepted` (fallback) | `Preparing` |
| 18 | Unrecognized `CaseStatus` value | `Unknown` (never a success state) |

Unknown source states are **never** mapped to a success state; the UI renders
`trkStUnknown`/`trkStUnknownHint` and the source-health panel shows
Unavailable/Stale per domain.

## Visibility

All statuses above are customer-visible by design (they are the projection).
Internal facts they never expose: task titles/notes, assignees, inspection
reasons/observations, NCR/investigation details, hold reasons, operator
identities, equipment, material/supplier data, price snapshots.

## Customer actions per status

| Customer status | Allowed action | Owner endpoint |
| --- | --- | --- |
| `Draft` (and `portal.orders.create`, writable account) | submit-order | `POST /api/v1/portal/orders/{id}/submit` (idempotent retry-safe) |
| `Received` + open intake clarification | respond-clarification | `POST /api/v1/portal/cases/{id}/intake/clarifications/{cid}/respond` |
| all others | none (tracking is read-only) | — |

No tracking endpoint accepts a status/ETA/milestone mutation; direct production
and Case state changes by clinic tokens return 403 (verified by
`Clinic_Cannot_Mutate_Production_Or_Case_State_Through_Tracking`).

## Aggregation (multi-product)

`CaseLine`s are the only item-level records; production tasks are case-scoped
in this domain (no `CaseLineId` on `ProductionTask`). The projection therefore:

- shows each item with its real Active/Cancelled line status;
- aggregates production at case level (task counts + states), explicitly
  labelling item-level production as “tracked at case level” in the UI;
- never claims per-item production milestones that have no source record.

## Versioning

Mapping version: **1** (this document and `CaseTrackingProjectionBuilder`).
Historical mapping stability: the projection is computed on read from source
facts, so older Cases are re-projected with the same rules; no persisted
mapping snapshots exist to become stale.
