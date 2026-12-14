# Feature 37 — ETA-AND-DELAY.md

## Planned completion (the only ETA this feature renders)

Feature 37 does **not** fabricate estimates. It renders Level A only:

- Source: `ScheduleAllocation` rows belonging to **published** plan versions
  (`Plan.Status ∈ Published/Active`, `Version.Status ∈ Published`,
  `IsCurrentVersion = Plan.CurrentVersionId == Version.VersionId`).
- Coverage: every active (non-cancelled, non-completed) production task of the
  Case must have a current published allocation.
  - All covered ⇒ `kind="planned"`, `plannedCompletionUtc = max(EndUtc)`,
    `sourceVersion` = contributing versions, `sourceUpdatedAtUtc` = latest
    `PublishedAtUtc`, `coveredTaskCount/activeTaskCount`.
  - Any active task uncovered ⇒ `kind="unavailable"`,
    `unavailableReason="schedule-incomplete"`.
  - No active work and tasks exist ⇒ `kind="completed"` with the actual
    latest task completion time (an actual, not an estimate).
  - No tasks at all ⇒ `kind="unavailable"`, `unavailableReason="no-active-work"`.
- Label honesty: the panel says “Planned completion — Published production
  schedule” and “Planned, not a delivery guarantee”. `Case.DueDate` (target),
  planned completion, dispatch and delivery dates stay separate fields.

## Estimate history

`ListPublishedAllocationsForCaseAsync` returns published **and superseded**
versions, so each published schedule revision is a historical
`CaseTrackingEstimateVersion` (version number, plan, `PublishedAtUtc`, planned
end, coverage, current flag). Estimates are never silently overwritten;
superseded versions remain visible and a superseded version can never replace
the current one (current selection uses `IsCurrentVersion`).

## Delay definition and detection

Computed per read (and by the monitor) in `CaseTrackingService.BuildDelay`:

| Category | Rule (real sources only) | DetectedAt |
| --- | --- | --- |
| `delivery-issue` | latest shipment Failed/Returned and Case not Cancelled | shipment `UpdatedAtUtc` |
| `target-date-exceeded` | `Case.DueDate` < today and Case Submitted/Accepted/Completed without a Delivered shipment | observation time |
| `schedule-later-than-target` | planned completion > `DueDate` end-of-day UTC | schedule `PublishedAtUtc` |

Order: delivery-issue → target-date-exceeded → schedule-later-than-target.
No delay is invented from task state alone; a Blocked task is shown via the
status (`Paused`) and production milestone (`Blocked`), not as a delay.
`DetectedAtUtc` for calendar passage is the evaluation time and is labelled
“Observed” in the UI.

## Delay notifications

- `CaseTrackingService.EvaluateDelayNotificationsAsync(orgId, caseId)`
  materializes the episode:
  - Active delay ⇒ `tracking-delay` in-app notifications for every active
    portal membership of the case clinic. Dedupe key encodes the fingerprint
    `category:targetDate:plannedEndTicks` + recipient, so duplicate events,
    retries and monitor reruns create **one** row per episode per recipient.
  - Source restored (no active delay, latest episode is `tracking-delay`) ⇒
    one `tracking-delay-resolved` per recipient; the original delay row
    remains as history.
- `CaseTrackingMonitor` (Infrastructure `BackgroundService`) evaluates only
  active cases with an authoritative `DueDate` (bounded 200, interval
  configurable `Tracking:MonitorIntervalSeconds`, default 300, disabled via
  `Tracking:MonitorEnabled=false` in focused test hosts).
- Channels: in-app only. No email/SMS provider is configured in this
  deployment, so no provider delivery evidence is claimed (see LIMITATIONS).
- Wording is customer-safe; categories map to
  `trkDelayTargetMissed` / `trkDelayScheduleLater` / `trkDelayDeliveryIssue`.

## Notification idempotency invariants

- `NotificationService.CreateAsync` check-then-insert + unique `DedupeKey`.
- Re-evaluating an unchanged delay creates no new row (verified by
  `Delay_Notification_Is_Idempotent_Per_Recipient_And_Resolves_Only_After_Source_Change`).
- Recipients are re-resolved from current memberships each evaluation; revoked
  memberships and closed accounts never receive rows.
