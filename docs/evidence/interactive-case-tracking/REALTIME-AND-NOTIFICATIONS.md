# Feature 37 — REALTIME-AND-NOTIFICATIONS.md

## Transport

- **Actual transport:** HTTP Server-Sent Events
  (`GET /api/v1/portal/cases/{id}/tracking/stream`) implemented in
  `src/DentalLab.Api/Endpoints/PortalTrackingEndpoints.cs` and
  `src/DentalLab.Api/Realtime/CaseTrackingBroker.cs`.
- The repository had **no** SignalR/WebSocket/SSE infrastructure before this
  feature; SSE was chosen because it rides the existing bearer-token fetch
  stack (access tokens live only in runtime memory, so `EventSource` could not
  carry auth) and needs no new server dependency.
- Scope: one Case per subscription, keyed by `(orgId, caseId)`; no global
  broadcast channel exists.
- Payloads: opaque `{kind, atUtc, sequence}` hints only. The client always
  refetches the authorized REST projection — a message can never carry
  cross-tenant data or bypass API authorization.
- Buffering disabled; `retry: 4000`; comment keep-alives every 15 s (each one
  re-validates access); `access-revoked` ends the stream when the portal scope
  disappears.

## Publishers (after committed transactions)

`CaseService.AddEventAsync` (all lifecycle events), `ProductionService`
(task create/start/block/complete/rework/inspection), `ShipmentService`
(create/ready/handover/deliver/fail/return), `PortalService`
(note/file/submit), `PortalIntakeService`/`IntakeReviewService`
(clarification ask/answer/resolve). A transport failure can never undo the
source transition.

## Client

`frontend/src/components/useCaseTrackingStream.ts` — fetch-based SSE with
bearer header, bounded exponential backoff (1 s→30 s), `access-revoked`
handling, and snapshot reconciliation on every hint. The tracking panel shows
honest `Live` / `Connecting` / `Updates paused` states (no fake live badge).
Fallback is always the manual refresh; the page never claims live when the
stream is down.

## Reconciliation/deduplication

- Timeline entries carry opaque ids; refetches merge by id, so reconnect never
  duplicates history.
- Source-order regression is impossible: the projection always reflects the
  **current** source rows; the status history ends with the current projection.
- Out-of-order hints are harmless (they only trigger a refetch).

## Notifications

- In-app only (existing `Notification` rows). New event types:
  `tracking-update`, `tracking-delay`, `tracking-delay-resolved`,
  `tracking-reply`, `tracking-customer-comment`.
- Recipients: active portal memberships of the Case clinic, re-resolved at
  evaluation time (never a stale contact). Account closure suppresses rows.
- Idempotency: `NotificationService` unique `DedupeKey`; delay fingerprint is
  `category:targetDate:plannedEndTicks`; retries, monitor reruns and duplicate
  source events cannot duplicate rows (verified).
- Provider: no email/SMS provider is configured in this deployment; delivery
  evidence beyond the in-app inbox is therefore not claimed.
- Portal surfaces: updates panel (`PortalUpdates`), unread badge, per-row
  mark-read via `POST /api/v1/portal/updates/{id}/read` (recipient + type
  validated).
- Delay evaluation: `CaseTrackingMonitor` (configurable
  `Tracking:MonitorIntervalSeconds`, default 300; disabled in focused test
  hosts) evaluates only active cases with an authoritative due date.
