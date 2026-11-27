# Feature 37 — TIMELINE-EVENT-CATALOG.md

All timeline events are produced server-side in
`CaseTrackingService.BuildTimeline` from real source rows. Internal actions
(unknown `CaseEvent.Action`s, task titles, handoff/ticket/internal notes,
non-Message note kinds) are **excluded** and also surfaced to staff in the
internal diagnostics view with `CustomerVisible=false`. Item ids are opaque
SHA-256 prefixes; ordering is `OccurredAtUtc` → category rank → id
(oldest-first), and pagination is cursor-based (`pageSize` ≤ 100, source cap
2000 items — see LIMITATIONS).

| Kind | Source record | Occurrence semantics | Category | Title key |
| --- | --- | --- | --- | --- |
| case.created | `CaseEvent` `case.created` | recorded at creation | submission | `trkEvtCaseCreated` |
| case.submitted | `CaseEvent` `case.submitted` | recorded at submission | submission | `trkEvtSubmitted` |
| case.accepted | `CaseEvent` `case.accepted` | recorded at acceptance | status | `trkEvtAccepted` |
| case.rejected | `CaseEvent` `case.rejected` | recorded at rejection (reason hidden) | status | `trkEvtRejected` |
| case.revised | `CaseEvent` `case.revised` | recorded at revision | status | `trkEvtRevised` |
| case.cancelled | `CaseEvent` `case.cancelled` | recorded at cancellation | status | `trkEvtCancelled` |
| case.completed | `CaseEvent` `case.completed` | recorded at completion | status | `trkEvtCompleted` |
| quality.passed | `CaseEvent` `case.qc-passed` | inspection recorded | quality | `trkEvtQcPassed` |
| quality.failed | `CaseEvent` `case.qc-failed` | inspection recorded | quality | `trkEvtQcFailed` |
| production.rework | `CaseEvent` `case.rework-created` | rework task created | production | `trkEvtRework` |
| production.operation-started / -completed / -skipped / -recorded | `CaseEvent` `case.operation-*` | recorded when the operation transitioned | production | `trkEvtOperationStarted` etc. |
| design.approved | `CaseEvent` `case.design-approved` | approval recorded | status | `trkEvtDesignApproved` |
| design.revision | `CaseEvent` `case.design-revision-created` | revision requested | customer-action | `trkEvtDesignRevision` |
| design.review-requested | `CaseEvent` `case.review-requested` | review requested | customer-action | `trkEvtReviewRequested` |
| production.started | earliest task `StartedAtUtc` | actual start timestamp | production | `trkEvtProductionStarted` |
| production.completed | latest task `CompletedAtUtc` when **all** non-cancelled tasks completed | actual completion timestamp | production | `trkEvtProductionCompleted` |
| quality.approved | `QualityInspection.ReviewedAtUtc` when ReviewStatus=Approved | review timestamp | quality | `trkEvtInspectionApproved` |
| quality.hold | active `QualityHold.CreatedAtUtc` | hold created | quality | `trkEvtQualityHold` |
| shipment.prepared | `Shipment.CreatedAtUtc` | shipment created | delivery | `trkEvtShipmentPrepared` |
| shipment.dispatched | `Shipment.HandedOverAtUtc` | handover timestamp | delivery | `trkEvtDispatched` |
| shipment.delivered | `Shipment.DeliveredAtUtc` | delivery confirmation | delivery | `trkEvtDelivered` |
| shipment.issue | `Shipment.UpdatedAtUtc` when Failed/Returned | last recorded update | delivery | `trkEvtDeliveryIssue` |
| comment | `CaseNote` with Kind=Message | note created | messages | `trkEvtComment` |
| document | `DigitalAsset` via `CaseAssetLink.PortalVisible=true` | asset created | documents | `trkEvtDocument` |
| clarification.asked / .answered | `CaseIntakeClarification` timestamps | asked/answered | customer-action | `trkEvtClarificationAsked` / `...Answered` |
| case.revision | `CaseRevision.CreatedAtUtc` (only when no `case.revised` event within ±2 s — legacy gap fill) | revision recorded | status | `trkEvtCaseUpdated` |

## Ordering, dedup, correction

- Deterministic tie-break: `UtcTicks` → fixed category rank → opaque id
  (ordinal). Client-side sorting is never the authority.
- Every entry carries an opaque `id`; duplicate source rows are deduped by
  source-id before output; SSE-refetches merge by id (no duplicates).
- Corrections: sources are append-only (`CaseEvent`, `CaseNote`,
  `QualityInspection`, shipment timestamps are immutable after the terminal
  transition); the projection never rewrites an event. Revisions and
  rework appear as new entries; history is never deleted.
- Late/out-of-order facts: the projection uses the source timestamps it
  received; the status projection always reflects the **current** source
  state, so an old fact can never regress the displayed status
  (`statusHistory` ends with the current projection).

## Status history

Derived from the same catalog over status-bearing kinds:
`case.created→Draft`, `case.submitted→Received`, `case.accepted→Preparing`,
`case.rejected→Rejected`, `case.cancelled→Cancelled`,
`case.completed→ReadyForDispatch`, `production.*→InProduction/Rework/Finishing`,
`quality.*→Rework/ReadyForDispatch/OnHold`, `shipment.dispatched→Dispatched`,
`shipment.delivered→Delivered`. Consecutive duplicates are collapsed; the last
row is always the current projection (source `projection`).
