# Feature 37 — MILESTONES.md

Milestones are computed on read by `CaseTrackingProjectionBuilder.Build`
(pure, unit-tested). There is no persisted milestone table, no manual
completion, and no progress percentage. The UI shows counts
(`{completed} of {applicable} recorded milestones complete`) plus per-stage
state — never a fabricated percentage.

## Catalog

| Code | Sequence | Completes only when… | Source |
| --- | --- | --- | --- |
| submitted | 1 | `Case.SubmittedAtUtc` exists | case |
| accepted | 2 | status Accepted/Completed (time `DecidedAtUtc`) | case |
| production | 3 | at least one non-cancelled task exists **and** every non-cancelled task is Completed (time = latest `CompletedAtUtc`) | production |
| quality | 4 | latest inspection is Pass with ReviewStatus Approved (time = `ReviewedAtUtc`) | quality |
| ready | 5 | Case status Completed | case |
| dispatched | 6 | a shipment reached HandedOver/Delivered (time = `HandedOverAtUtc`) | shipment |
| delivered | 7 | a shipment reached Delivered (time = `DeliveredAtUtc`) | shipment |

## States

`Completed`, `Current`, `Upcoming`, `Blocked`, `Unknown`, `NotApplicable`.

- `Blocked`: acceptance blocked by Rejection; production blocked by a Blocked
  task; quality blocked by latest Fail/Rejected/ChangesRequested review;
  dispatch/delivery blocked by Failed/Returned shipment.
- `Unknown`: a source the domain should produce is absent (e.g. no inspection
  recorded on a completed Case). It is never shown as complete.
- `NotApplicable`: after Rejected/Cancelled for stages that can no longer
  occur.
- `Reopened`: an open Rework task after other tasks completed — the original
  completion history is preserved and the production stage returns to Current
  with `reopened=true`.

## Trigger integrity

- No customer action completes a milestone; the owning domain records the
  source fact (submit/accept, task complete, inspection review approval,
  shipment handover/delivery) and the projection follows.
- A completed Case with zero tasks shows production `Upcoming`, not
  `Completed` (no source record exists).

## Item-level handling

`CaseLine` statuses (Active/Cancelled) are displayed per item; production
milestones are case-scoped because `ProductionTask` has no line reference
(this domain). The UI states this explicitly instead of inventing per-item
milestones. Rework reopens the case-level production stage and never erases
the prior completion timestamps.

## Progress calculation

`completedMilestones` = stages in `Completed`.
`applicableMilestones` = stages not `NotApplicable`.
No weighting, no partial percentages. The panel renders
“{completed} of {applicable} recorded milestones complete”.
