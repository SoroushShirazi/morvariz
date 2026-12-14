# Feature 37 — API.md

All routes are JSON problem+json on failure (`code`, `correlationId`, `locale`).

## Customer portal (`/api/v1/portal`, auth `perm:portal.read` unless noted)

| Method | Route | Purpose | Notes |
| --- | --- | --- | --- |
| GET | `/cases/{caseId}/tracking?pageSize=&cursor=&category=` | tracking projection: summary, milestones, items, timeline, status history, estimate history, files, notes, shipments, clarifications, source health | blind 404 outside clinic; pageSize ≤ 100; cursor is opaque; `category` filters timeline |
| GET | `/cases/{caseId}/tracking/stream` | authorized SSE hint stream | revalidates access per event + heartbeat; `access-revoked` on revocation |
| GET | `/updates?take=` | recipient-scoped `tracking-*` inbox + unread count | take ≤ 50 |
| POST | `/updates/{notificationId}/read` | mark own tracking notification read | recipient + type validated |

## Internal operations (`/api/v1/orgs`)

| Method | Route | Permission | Purpose |
| --- | --- | --- | --- |
| GET | `/{orgId}/cases/{caseId}/tracking?pageSize=&cursor=&category=` | `cases.read` | exact customer view + source/visibility diagnostics (staff only) |
| PUT | `/{orgId}/cases/{caseId}/assets/{assetId}/portal-visibility` `{visible}` | `assets.share` | explicit customer sharing/hiding of one case file |

## Existing endpoints extended (owner domains, unchanged semantics)

- `PortalService` note/file/submit now publish realtime hints and
  customer-comment notifications; no contract change.
- `DigitalAssetService.ListPortalAsync` / `DownloadPortalAsync` now honor
  `CaseAssetLink.PortalVisible` (Feature 36 endpoints, same shapes).
- `NotificationService` accepts the five new `tracking-*` event types.

## DTO highlights (camelCase JSON)

- `CaseTrackingSummary`: `caseId, caseNumber, patientRef, sourceStatus,
  customerStatus, statusDescriptionKey, currentMilestoneCode, createdAtUtc,
  submittedAtUtc, dueDate, priority, lastVerifiedAtUtc, actionRequired,
  availableActions[], completedMilestones, applicableMilestones,
  productionTaskCount, completedProductionTaskCount, hasQualityHold,
  hasOpenRework, estimate, delay`.
- `CaseTrackingEstimate`: `kind` (`planned` | `completed` | `unavailable`),
  `plannedCompletionUtc`, `source`, `sourceVersion`, `sourceUpdatedAtUtc`,
  `unavailableReason` (`schedule-incomplete` | `no-active-work`),
  `coveredTaskCount`, `activeTaskCount`.
- `CaseTrackingDelay`: `category` (`delivery-issue` | `target-date-exceeded` |
  `schedule-later-than-target`), `source`, `active`, `targetDate`,
  `plannedCompletionUtc`, `detectedAtUtc`, `safeDetail`.
- `CaseTrackingMilestone`: `code`, `state` (`Completed|Current|Upcoming|
  Blocked|Unknown|NotApplicable`), `reopened`, `completedAtUtc`, `source`,
  `sequence`.
- `CaseTrackingTimelineItem`: opaque `id`, `kind`, `category`, `titleKey`,
  `occurredAtUtc`, `recordedAtUtc`, `detail` (always null), `relatedType`,
  `relatedId`.
- `CaseTrackingStatusTransition`: opaque `id`, `fromCode`, `toCode`, `source`
  (`case|production|quality|shipment|projection`), timestamps.
- `CaseTrackingUpdate`: `notificationId, eventType, caseId, caseNumber,
  createdAtUtc, readAtUtc`.

## Error behavior

- Unknown/foreign/other-clinic ids: blind `404`.
- No portal scope or revoked scope: `403`.
- Closed account: `403` (customer-safe message).
- Invalid cursor/category: ignored safely (cursor) or unfiltered (category),
  never a crash.
- Stale browser data never moves a projection backwards: the view always
  reflects the current source rows.
