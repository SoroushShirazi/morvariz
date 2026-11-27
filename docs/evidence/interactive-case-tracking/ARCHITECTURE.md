# Feature 37 — ARCHITECTURE.md

## Ownership map

| State | Owner | Feature 37 role |
| --- | --- | --- |
| Case status/decisions | `CaseService` | read-only source; actions surface as `availableActions` |
| Production task/operation state | `ProductionService` / `ManufacturingService` | read-only source; aggregated, titles never shown |
| Quality inspection/hold | `ProductionService` / `QualityHoldService` / `InspectionReviewService` | read-only source; safe categories only |
| Shipment/delivery | `ShipmentService` | read-only source |
| Planned completion | `SchedulingService` published versions | read-only source; ETA history from superseded published versions |
| Files | `DigitalAssetService` + `CaseAssetLink.PortalVisible` | customer-visible subset; upload/download unchanged |
| Comments | `CaseNote` (Kind=Message ⇒ customer-visible) | portal compose/reply only |
| Notifications | `NotificationService` (DedupeKey) | new tracking event types, recipient resolution |
| Realtime | `CaseTrackingBroker` (new, Api) | hints only; REST snapshot is the reconciliation truth |

## Projection

`CaseTrackingService.GetMyAsync` → loads real source rows per case and runs
`CaseTrackingProjectionBuilder.Build` (pure function; unit-tested) to produce:

- `customerStatus` from Case status + task/inspection/shipment/hold facts.
- milestones (7 fixed stages) with Completed/Current/Upcoming/Blocked/Unknown/
  NotApplicable + reopened flag.
- planned completion (published schedule covering every active task, else
  `unavailable` with an explicit reason).
- delay (target-date-exceeded / schedule-later-than-target / delivery-issue).
- timeline (whitelisted CaseEvents + aggregate production/quality/shipment
  facts + messages + portal-visible documents + clarifications + revisions),
  opaque item ids, cursor pagination (oldest-first, page ≤ 100, source cap
  2000).
- status history (derived transitions over the timeline + final current
  projection, never a mutable status list).

No tracking table stores statuses, milestones, ETAs or timeline copies. Delay
episode evidence reuses recipient notification rows (`tracking-delay` /
`tracking-delay-resolved`) whose `DedupeKey` encodes the episode fingerprint.

## Event flow

1. Owner service commits a transition (Case accept/complete, task start/block/
   complete, inspection record/review, shipment handover/deliver/fail/return,
   portal note/file, intake clarification).
2. After `SaveChanges`, the owner calls
   `ICaseTrackingRealtimePublisher.Publish(orgId, clinicId, caseId, kind, sourceId)`
   (never before commit; a notification failure never rolls back the source).
3. `CaseTrackingBroker` fans out an opaque `{kind, atUtc, sequence}` hint to
   per-case subscribers (bounded channels, drop-oldest).
4. The SSE endpoint revalidates full portal authorization
   (`CaseTrackingService.CanAccessAsync`: membership + portal scope + active
   org + account gate + case ownership) **before each delivery** and on a
   15 s heartbeat; revocation sends `access-revoked` and closes.
5. The client refetches the authorized `/tracking` projection (and the parent
   page's notes/files/shipments) — signals never carry case payloads.

## Notification flow

- Case lifecycle events → `CaseTrackingService.CaseEventAsync` (from
  `CaseService.AddEventAsync`) → idempotent `tracking-update` rows for active
  portal members of the case clinic (account gate applies).
- Laboratory Message notes → `tracking-reply`; portal customer comments →
  `tracking-customer-comment` to the responsible internal member.
- Delay evaluation → `CaseTrackingService.EvaluateDelayNotificationsAsync`
  (called by the bounded `CaseTrackingMonitor`, interval 300 s configurable,
  only cases with due dates): active delay ⇒ one `tracking-delay` per recipient
  per fingerprint; source restored ⇒ one `tracking-delay-resolved`.
- Portal updates panel reads only the recipient's `tracking-*` rows.

## Authorization boundaries

- Every tracking endpoint is behind `perm:portal.read` + server-side clinic
  scope; unknown/foreign/other-clinic ids are identical blind 404s.
- Child resources (timeline, status history, milestones, ETA, delay, comments,
  files, updates, stream) reuse the same case gate; the file download gate also
  requires `CaseAssetLink.PortalVisible`.
- Internal preview (`GET /api/v1/orgs/{org}/cases/{id}/tracking`,
  `perm:cases.read`) returns the exact customer view + source/visibility
  diagnostics; it never grants portal authority and shows no raw internal
  payloads.
- No endpoint accepts a customer-supplied status/progress/ETA/milestone value.

## Consistency and retry

- Source domains keep their own rowversion concurrency; tracking reads are
  snapshots per request.
- SSE is at-most-once per hint with drop-oldest buffers; missed events are
  reconciled by refetching the REST snapshot (duplicates prevented by opaque
  ids on the timeline and by `DedupeKey` on notifications).
- The monitor is idempotent; duplicate evaluation creates no duplicate rows
  (unique `DedupeKey` + check-then-insert).
